using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarbleRace.Scenery
{
    /// <summary>
    /// Builds the world around a track from a TrackTheme: a ground plane that runs back to a horizon
    /// just above the top of the track (the camera looks down at it, so the landscape fills the view
    /// behind the track at every height), water, distant mountains, clouds, scattered decor, sky,
    /// light, fog and weather. Nothing here has a collider: it never touches the race.
    /// An empty theme id = the plain studio look the scene was built with.
    /// </summary>
    public class EnvironmentBuilder : MonoBehaviour
    {
        public static EnvironmentBuilder Current { get; private set; }

        [SerializeField] ThemeLibrary library;
        [SerializeField] Camera cam;
        [SerializeField] Light sun;
        [Tooltip("Hidden while a theme is shown (studio backdrop, grid).")]
        [SerializeField] GameObject[] studioOnly;
        [SerializeField] int maxObjects = 900;

        public ThemeLibrary Library => library;
        public string ThemeId { get; private set; } = "";

        Transform _root;
        string _builtKey;
        // studio look, restored for an empty theme
        Color _sunColor, _camBg, _ambSky, _ambEq, _ambGround;
        float _sunIntensity, _camFar;
        Quaternion _sunRot;
        AmbientMode _ambMode;
        bool _fog;

        const float Pitch = 30f;
        static readonly float Cos = Mathf.Cos(Pitch * Mathf.Deg2Rad), Sin = Mathf.Sin(Pitch * Mathf.Deg2Rad);

        void Awake()
        {
            Current = this;
            if (!cam) cam = Camera.main;
            if (sun) { _sunColor = sun.color; _sunIntensity = sun.intensity; _sunRot = sun.transform.rotation; }
            _camBg = cam.backgroundColor; _camFar = cam.farClipPlane;
            _ambMode = RenderSettings.ambientMode;
            _ambSky = RenderSettings.ambientSkyColor; _ambEq = RenderSettings.ambientEquatorColor; _ambGround = RenderSettings.ambientGroundColor;
            _fog = RenderSettings.fog;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        /// <summary>Shows the theme around a track with these bounds. Same theme + bounds + seed = no rebuild.</summary>
        public void Apply(string themeId, Bounds track, string seedText)
        {
            themeId ??= "";
            var theme = library ? library.Get(themeId) : null;
            if (theme == null) themeId = "";
            string key = $"{themeId}|{track.min.x:0.0},{track.min.y:0.0},{track.max.x:0.0},{track.max.y:0.0}|{seedText}";
            ThemeId = themeId;
            if (key == _builtKey) return;
            _builtKey = key;

            if (_root) Destroy(_root.gameObject);
            _root = null;
            foreach (var g in _cameraChildren) if (g) Destroy(g);
            _cameraChildren.Clear();
            foreach (var go in studioOnly) if (go) go.SetActive(theme == null);
            if (theme == null) { RestoreStudio(); return; }

            _root = new GameObject("Environment").transform;
            _root.SetParent(transform, false);
            var rng = new System.Random(Hash(themeId + "/" + seedText));
            Light(theme, track);
            Build(theme, track, rng);
        }

        void RestoreStudio()
        {
            if (sun) { sun.color = _sunColor; sun.intensity = _sunIntensity; sun.transform.rotation = _sunRot; }
            cam.backgroundColor = _camBg;
            cam.farClipPlane = _camFar;
            RenderSettings.ambientMode = _ambMode;
            RenderSettings.ambientSkyColor = _ambSky; RenderSettings.ambientEquatorColor = _ambEq; RenderSettings.ambientGroundColor = _ambGround;
            RenderSettings.fog = _fog;
        }

        // ------------------------------------------------------------------ layout

        float _y0, _zEnd, _xMin, _xMax;

        void Light(TrackTheme t, Bounds b)
        {
            if (sun) { sun.color = t.sunColor; sun.intensity = t.sunIntensity; sun.transform.rotation = Quaternion.Euler(t.sunEuler); }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.ambientSky;
            RenderSettings.ambientEquatorColor = t.ambientEquator;
            RenderSettings.ambientGroundColor = t.ambientGround;
            cam.backgroundColor = t.horizon;
            cam.farClipPlane = 260f;
        }

        void Build(TrackTheme t, Bounds b, System.Random rng)
        {
            _y0 = b.min.y - 1.0f;
            // the ground's far edge shows up a little above the top of the track
            _zEnd = Mathf.Max(24f, ((b.max.y - _y0) * Cos + 2.2f) / Sin);
            float halfW = Mathf.Max(b.extents.x + 14f, 18f);
            _xMin = b.center.x - halfW; _xMax = b.center.x + halfW;

            float horizonDepth = 25f + _zEnd * Cos;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.fogColor;
            RenderSettings.fogStartDistance = horizonDepth * t.fogNear;
            RenderSettings.fogEndDistance = horizonDepth * t.fogFar;

            Sky(t);

            // ground + water
            float zShore = t.water && t.waterFrom >= 0f ? Mathf.Lerp(2f, _zEnd, t.waterFrom) : _zEnd + 60f;
            Plane("Ground", t.ground, _xMin - 30f, _xMax + 30f, -25f, Mathf.Min(zShore + 0.6f, _zEnd + 60f), _y0, true);
            if (t.water && t.waterFrom >= 0f)
                Plane("Water", t.water, _xMin - 60f, _xMax + 60f, zShore - 0.4f, _zEnd + 140f, _y0 - 0.06f, true);
            foreach (var s in t.stripes)
            {
                if (s == null || !s.material) continue;
                float z = Depth(s.depth);
                Plane("Stripe", s.material, _xMin - 30f, _xMax + 30f, z - s.width * 0.5f, z + s.width * 0.5f, _y0 + 0.012f, true);
            }

            Mountains(t, rng);
            Clouds(t, rng);
            Decor(t, rng, zShore);
            Weather(t);

            // static batching: hundreds of small props -> a few draw calls
            var statics = new GameObject("Static").transform;
            statics.SetParent(_root, false);
            var props = new List<Transform>();
            foreach (Transform c in _root) if (c.name.StartsWith("D_")) props.Add(c);
            foreach (var c in props) c.SetParent(statics, true);
            StaticBatchingUtility.Combine(statics.gameObject);
        }

        /// <summary>0 = just behind the track, 1 = in front of the distant mountains.</summary>
        float Depth(float d) => Mathf.Lerp(2.2f, _zEnd - 15f, d);

        void Sky(TrackTheme t)
        {
            if (!t.skyMaterial) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Sky";
            q.transform.SetParent(cam.transform, false);
            q.transform.localPosition = new Vector3(0, 0, cam.farClipPlane * 0.96f);
            q.transform.localRotation = Quaternion.identity;
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = t.skyMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            q.AddComponent<CameraFill>().cam = cam;
            _cameraChildren.Add(q);   // camera children are not under _root
        }

        readonly List<GameObject> _cameraChildren = new List<GameObject>();

        void Plane(string name, Material m, float x0, float x1, float z0, float z1, float y, bool receive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0) };
            mesh.uv = new[] { new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1), new Vector2(x1, z0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = receive;
        }

        void Mountains(TrackTheme t, System.Random rng)
        {
            if (!t.mountain || t.mountains <= 0) return;
            float x = _xMin - 25f;
            float step = (_xMax - _xMin + 50f) / t.mountains;
            for (int i = 0; i < t.mountains; i++, x += step)
            {
                float h = Lerp(rng, t.mountainHeight.x, t.mountainHeight.y);
                float r = h * Lerp(rng, 0.9f, 1.4f);
                float z = _zEnd - Lerp(rng, 4f, 13f);
                var pos = new Vector3(x + Lerp(rng, -0.3f, 0.3f) * step, _y0 - 0.2f, z);
                float rot = Lerp(rng, 0f, 360f);
                Cone("Mountain", t.mountain, pos, r, h, rot, 0f, 1f);
                if (t.mountainCap) Cone("Cap", t.mountainCap, pos, r, h, rot, 0.62f, 1.004f);
            }
        }

        /// <summary>Flat-shaded 7-sided cone; from..1 = the part of it to build (a cap uses 0.62..1).</summary>
        void Cone(string name, Material m, Vector3 pos, float radius, float height, float yaw, float from, float grow)
        {
            const int n = 7;
            var v = new List<Vector3>(); var tri = new List<int>();
            var apex = new Vector3(0, height * grow, 0);
            for (int i = 0; i < n; i++)
            {
                float a0 = (i / (float)n) * Mathf.PI * 2f, a1 = ((i + 1) / (float)n) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius * grow;
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius * grow;
                if (from > 0f) { p0 = Vector3.Lerp(p0, apex, from); p1 = Vector3.Lerp(p1, apex, from); }
                int k = v.Count;
                v.Add(p0); v.Add(apex); v.Add(p1);
                tri.Add(k); tri.Add(k + 1); tri.Add(k + 2);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Mesh _sphere;

        void Clouds(TrackTheme t, System.Random rng)
        {
            if (!t.cloud || t.clouds <= 0) return;
            if (!_sphere)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            for (int i = 0; i < t.clouds; i++)
            {
                var c = new GameObject("Cloud").transform;
                c.SetParent(_root, false);
                // beyond the ground's edge and high enough to sit in the sky band
                float z = _zEnd + Lerp(rng, 4f, 20f);
                float y = _y0 + Lerp(rng, 1.5f, 10f);
                c.position = new Vector3(Lerp(rng, _xMin, _xMax), y, z);
                float s = Lerp(rng, 1.4f, 2.6f);
                int puffs = 4 + rng.Next(3);
                for (int p = 0; p < puffs; p++)
                {
                    var g = new GameObject("Puff");
                    g.transform.SetParent(c, false);
                    float px = (p - (puffs - 1) * 0.5f) * 0.75f * s;
                    float py = Lerp(rng, -0.1f, 0.35f) * s;
                    g.transform.localPosition = new Vector3(px, py, Lerp(rng, -0.3f, 0.3f));
                    float ps = s * Lerp(rng, 0.8f, 1.35f) * (1f - Mathf.Abs(px) / (puffs * s) * 0.6f);
                    g.transform.localScale = new Vector3(ps, ps * 0.72f, ps);
                    g.AddComponent<MeshFilter>().sharedMesh = _sphere;
                    var r = g.AddComponent<MeshRenderer>();
                    r.sharedMaterial = t.cloud;
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                }
            }
        }

        struct Spot { public Vector2 p; public float r; }

        void Decor(TrackTheme t, System.Random rng, float zShore)
        {
            var spots = new List<Spot>();
            int total = 0;
            foreach (var g in t.decor)
            {
                if (g == null || g.prefabs == null || g.prefabs.Length == 0) continue;
                float zA = Depth(g.depth.x), zB = Depth(g.depth.y);
                if (g.layout == DecorLayout.Rows)
                {
                    for (float z = zA; z <= zB + 0.01f; z += Mathf.Max(0.5f, g.rowGap))
                        for (float x = _xMin; x <= _xMax; x += Mathf.Max(0.3f, g.density))
                        {
                            if (total >= maxObjects) return;
                            var p = new Vector2(x + Lerp(rng, -0.15f, 0.15f) * g.density, z + Lerp(rng, -0.2f, 0.2f));
                            if (!Fits(g, p, zShore)) continue;
                            float yaw = g.yaw + (g.randomYaw ? 90f * rng.Next(4) : 0f);
                            if (Place(g, rng, p, yaw, spots)) total++;
                        }
                    continue;
                }
                var zones = new List<Vector2> { new Vector2(zA, zB) };
                if (g.front) zones.Add(new Vector2(-12f, -2.6f));
                foreach (var zone in zones)
                {
                    float area = (_xMax - _xMin) * Mathf.Max(0f, zone.y - zone.x);
                    int n = Mathf.RoundToInt(g.density * area / 10f);
                    for (int i = 0, tries = 0; i < n && tries < n * 4; tries++)
                    {
                        if (total >= maxObjects) return;
                        var p = new Vector2(Lerp(rng, _xMin, _xMax), Lerp(rng, zone.x, zone.y));
                        if (!Fits(g, p, zShore)) continue;
                        if (Place(g, rng, p, g.randomYaw ? Lerp(rng, 0f, 360f) : g.yaw, spots)) { i++; total++; }
                    }
                }
            }
        }

        bool Fits(DecorGroup g, Vector2 p, float zShore)
        {
            bool water = p.y > zShore + 0.3f;
            return g.onWater ? water : !water && p.y < zShore - 0.5f;
        }

        bool Place(DecorGroup g, System.Random rng, Vector2 p, float yaw, List<Spot> spots)
        {
            float s = Lerp(rng, g.scale.x, g.scale.y);
            float r = g.minSpacing * s * 0.5f;
            foreach (var o in spots)
                if ((o.p - p).sqrMagnitude < (o.r + r) * (o.r + r)) return false;
            spots.Add(new Spot { p = p, r = r });
            var prefab = g.prefabs[rng.Next(g.prefabs.Length)];
            if (!prefab) return false;
            var go = Instantiate(prefab, new Vector3(p.x, _y0 + (g.onWater ? -0.04f : 0f), p.y), Quaternion.Euler(0, yaw, 0), _root);
            go.name = "D_" + prefab.name;
            go.transform.localScale = Vector3.one * s;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var rr in go.GetComponentsInChildren<Renderer>())
            {
                rr.shadowCastingMode = g.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                rr.receiveShadows = true;
            }
            return true;
        }

        void Weather(TrackTheme t)
        {
            if (t.weather == WeatherKind.None || !t.weatherMaterial) return;
            var go = new GameObject("Weather");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, 9f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f;
            main.maxParticles = 800;
            main.playOnAwake = true;
            main.prewarm = true;
            main.loop = true;
            var em = ps.emission;
            em.rateOverTime = t.weatherRate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            var noise = ps.noise;
            var rot = ps.rotationOverLifetime;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            float fall = 1f;
            Color c2 = t.weatherColor;
            switch (t.weather)
            {
                case WeatherKind.Snow:
                    fall = 1.1f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                    vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                    noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.4f;
                    break;
                case WeatherKind.Dust:
                    fall = 0.55f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
                    vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
                    noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.6f;
                    break;
                case WeatherKind.Leaves:
                    fall = 0.8f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.18f);
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                    rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
                    noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.5f;
                    c2 = Color.Lerp(t.weatherColor, new Color(0.95f, 0.55f, 0.15f), 0.7f);
                    break;
                case WeatherKind.Pollen:
                    fall = 0.35f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                    vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.3f);
                    noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.5f;
                    break;
            }
            main.startColor = new ParticleSystem.MinMaxGradient(t.weatherColor, c2);
            vel.y = new ParticleSystem.MinMaxCurve(-fall * 1.25f, -fall * 0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = t.weatherMaterial;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            var fill = go.AddComponent<CameraFill>();
            fill.cam = cam; fill.weather = ps; fill.fallSpeed = fall;
            fill.Fit();
            ps.Play();
            _cameraChildren.Add(go);
        }

        // ------------------------------------------------------------------ helpers

        static float Lerp(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static int Hash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }
    }

}
