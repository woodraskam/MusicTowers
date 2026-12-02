using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// A path-following enemy. Only the art comes from Secret of Woodana (Resources/Enemies/&lt;art&gt;, made by
    /// Music Towers &gt; Import Woodana Enemy Art); the brain is this: walk the path, take hits, get slowed or
    /// stunned, scare fans off at the end.
    /// </summary>
    public sealed class Enemy : MonoBehaviour
    {
        public EnemyDef Def { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        /// <summary>Metres walked along the path: towers target the enemy furthest along.</summary>
        public float Distance { get; private set; }
        public bool Alive => Health > 0;

        LevelRunner _runner;
        PathLine _path;
        Transform _art, _bar, _barRoot;
        Animator _animator;
        float _slowFactor = 1, _slowUntil, _stunUntil, _flash;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        float _sidestep;
        bool _glowing;

        public void Init(EnemyDef def, PathLine path, LevelRunner runner, float healthScale)
        {
            Def = def;
            _path = path;
            _runner = runner;
            MaxHealth = Health = def.health * healthScale;
            name = def.id;
            BuildArt();
            transform.position = path.PointAt(0, out var dir);
            transform.rotation = Quaternion.LookRotation(dir);
        }

        void BuildArt()
        {
            var prefab = string.IsNullOrEmpty(Def.art) ? null : Resources.Load<GameObject>("Enemies/" + Def.art);
            GameObject art;
            if (prefab != null)
            {
                art = Instantiate(prefab, transform);
                art.transform.localPosition = Vector3.zero;
                art.transform.localRotation = Quaternion.identity;
                _animator = art.GetComponentInChildren<Animator>();
                PlayWalk();
                // Woodana sizes its enemies for a third-person camera; scale them to read from the tower camera.
                if (Def.height > 0)
                {
                    var rs = art.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        var b = rs[0].bounds;
                        foreach (var r in rs) b.Encapsulate(r.bounds);
                        var h = b.size.y;
                        if (h > 0.01f) art.transform.localScale *= Def.height / h;
                    }
                }
            }
            else
            {
                // Placeholder shapes until the Woodana art is imported.
                var c = Look.Hex(Def.color);
                art = new GameObject("Placeholder");
                art.transform.SetParent(transform, false);
                switch (Def.role)
                {
                    case "tank":
                    case "boss":
                        Look.Shape(PrimitiveType.Cube, art.transform, new Vector3(0, 0.4f, 0), new Vector3(0.8f, 0.8f, 1.2f), c);
                        Look.Shape(PrimitiveType.Cube, art.transform, new Vector3(0, 0.75f, 0.6f), new Vector3(0.5f, 0.4f, 0.4f), c * 0.8f);
                        break;
                    case "dodger":
                        Look.Shape(PrimitiveType.Capsule, art.transform, new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.45f, 0.5f), c);
                        break;
                    default:
                        Look.Shape(PrimitiveType.Sphere, art.transform, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.5f, 0.5f), c);
                        break;
                }
            }
            art.transform.localScale *= Def.scale;
            _art = art.transform;
            _renderers = art.GetComponentsInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();

            // Health bar: a dark back and a coloured fill that shrinks.
            _barRoot = new GameObject("HealthBar").transform;
            _barRoot.SetParent(transform, false);
            _barRoot.localPosition = new Vector3(0, (Def.height > 0 ? Def.height * Def.scale + 0.35f : 1.3f * Mathf.Max(1, Def.scale * 0.8f)), 0);
            Look.Shape(PrimitiveType.Cube, _barRoot, Vector3.zero, new Vector3(0.9f, 0.08f, 0.08f), new Color(0.1f, 0.1f, 0.1f));
            _bar = Look.Shape(PrimitiveType.Cube, _barRoot, new Vector3(0, 0, -0.01f), new Vector3(0.88f, 0.1f, 0.1f), Look.Hex("#6bff6b")).transform;
            _barRoot.gameObject.SetActive(false);
        }

        void PlayWalk()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return;
            foreach (var state in new[] { "Walk", "Run", "Move" })
            {
                var hash = Animator.StringToHash(state);
                if (_animator.HasState(0, hash))
                {
                    _animator.Play(hash, 0, Random.value);
                    return;
                }
            }
        }

        /// <summary>Dodgers phase out on the off-beat 8ths: a tower firing on the "and" misses them.</summary>
        public bool CanBeHit(long step) => Alive && !(Def.dodgesOffbeats && BeatClock.IsOffbeat8th(step));

        public bool Damage(float amount, long step)
        {
            if (!CanBeHit(step)) return false;
            Health -= amount;
            _flash = 1;
            _barRoot.gameObject.SetActive(true);
            if (Health <= 0)
            {
                Health = 0;
                _runner.OnKilled(this);
                Destroy(gameObject);
            }
            return true;
        }

        public void Slow(float factor, float seconds)
        {
            _slowFactor = Time.time < _slowUntil ? Mathf.Min(_slowFactor, factor) : factor;
            _slowUntil = Mathf.Max(_slowUntil, Time.time + seconds);
        }

        public void Stun(float seconds) => _stunUntil = Mathf.Max(_stunUntil, Time.time + seconds);

        /// <summary>Pushes the enemy back along the path (bosses resist: the push is divided by their scale).</summary>
        public void Knockback(float metres) => Distance = Mathf.Max(0, Distance - metres / Mathf.Max(1f, Def.scale));

        void Update()
        {
            if (!Alive) return;
            var speed = Def.speed;
            if (Time.time < _slowUntil) speed *= _slowFactor;
            else _slowFactor = 1;
            if (Time.time < _stunUntil) speed = 0;

            Distance += speed * Time.deltaTime;
            if (Distance >= _path.Length)
            {
                _runner.OnLeaked(this);
                Destroy(gameObject);
                return;
            }

            var pos = _path.PointAt(Distance, out var dir);
            var side = Vector3.Cross(Vector3.up, dir);

            // Bob on the beat; dodgers also hop sideways out of the way on the off-beats.
            var conductor = _runner.Conductor;
            var beatPhase = conductor.Running ? (float)(conductor.Clock.StepAt(AudioSettings.dspTime) / BeatClock.StepsPerBeat % 1.0) : 0;
            var hop = Mathf.Abs(Mathf.Sin(beatPhase * Mathf.PI)) * 0.12f;
            var dodging = Def.dodgesOffbeats && BeatClock.IsOffbeat8th(conductor.CurrentStep);
            _sidestep = Mathf.MoveTowards(_sidestep, dodging ? 0.55f : 0, Time.deltaTime * 8);

            transform.position = pos + side * _sidestep;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 10);
            _art.localPosition = new Vector3(0, hop, 0);

            _bar.localScale = new Vector3(0.88f * Health / MaxHealth, 0.1f, 0.1f);
            _bar.localPosition = new Vector3(-0.44f * (1 - Health / MaxHealth), 0, -0.01f);
            var cam = Camera.main;
            if (cam) _barRoot.rotation = cam.transform.rotation;

            var glowing = _flash > 0 || dodging;
            if (glowing || _glowing)
            {
                _glowing = glowing;
                _flash = Mathf.Max(0, _flash - Time.deltaTime * 8);
                var glow = dodging ? new Color(0.25f, 0.2f, 0.4f) : Color.white * _flash * 0.8f;
                foreach (var r in _renderers)
                {
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(Look.EmissionId, glow);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
