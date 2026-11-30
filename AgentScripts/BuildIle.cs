// Constructeur de la scÃ¨ne Â« Ile Â». ExÃ©cutÃ© via :
//   unity command script run --file AgentScripts/BuildIle.cs --entry BuildIle.All
// Hors de Assets/ : ce fichier n'est pas compilÃ© dans le projet.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class BuildIle
{
    const string MatDir = "Assets/Materials";
    const string ModelDir = "Assets/Models";
    const string PrefabDir = "Assets/Prefabs";
    const string ScenePath = "Assets/Scenes/Ile.unity";

    // ---------------------------------------------------------------- relief
    const float IslandRadius = 22f;
    static readonly Vector2 HillPos = new Vector2(5f, -4f);

    public static float Height(float x, float z)
    {
        float ang = Mathf.Atan2(z, x);
        // bord irrÃ©gulier
        float r = IslandRadius * (1f + 0.10f * Mathf.Sin(ang * 3f + 0.7f) + 0.06f * Mathf.Sin(ang * 5f + 2.1f));
        float d = Mathf.Sqrt(x * x + z * z) / r;
        float plateau = 1.6f * (1f - Smooth(0.55f, 1.0f, d));        // plateau doux
        float slope = -2.5f * Smooth(0.85f, 1.6f, d);                  // descend sous l'eau
        float hx = x - HillPos.x, hz = z - HillPos.y;
        float hill = 4.2f * Mathf.Exp(-(hx * hx + hz * hz) / (2f * 5.5f * 5.5f));
        float bumps = 0.25f * Mathf.Sin(x * 0.45f) * Mathf.Cos(z * 0.38f) * (1f - Smooth(0.6f, 0.95f, d));
        return plateau + slope + hill + bumps - 0.35f;
    }

    static float Smooth(float a, float b, float t)
    {
        t = Mathf.Clamp01((t - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ---------------------------------------------------------------- entrÃ©e
    public static string All()
    {
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets", "Models");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets", "Scenes");

        var mats = BuildMaterials();
        var meshes = BuildMeshes();
        var prefabs = BuildPrefabs(mats, meshes);
        BuildScene(mats, meshes, prefabs);
        ConfigureShadows();
        AssetDatabase.SaveAssets();
        return "OK";
    }

    // ---------------------------------------------------------------- matÃ©riaux
    static Dictionary<string, Material> BuildMaterials()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Dictionary<string, Material>();
        Material Make(string name, string hex, float smooth = 0.1f)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = lit;
            ColorUtility.TryParseHtmlString(hex, out var c);
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.SetFloat("_SpecularHighlights", smooth > 0.3f ? 1f : 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            m[name] = mat;
            return mat;
        }
        Make("Sable", "#EBD39A");
        Make("Herbe", "#6DBE45");
        Make("HerbeFoncee", "#4E9A36");
        Make("Tronc", "#8B5E34");
        Make("Palme", "#3FA34D");
        Make("NoixCoco", "#5A3B1E");
        Make("Rocher", "#8C939E");
        Make("Bois", "#B07A45");
        Make("BoisFonce", "#6E4626");
        Make("Toit", "#D8A94A");
        Make("Eau", "#1F86C4", 0.35f);

        // Ciel procÃ©dural (shader intÃ©grÃ©, supportÃ© sur WebGL)
        string skyPath = $"{MatDir}/Ciel.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 0.75f);
        sky.SetColor("_SkyTint", new Color(0.45f, 0.62f, 0.85f));
        sky.SetColor("_GroundColor", new Color(0.55f, 0.70f, 0.80f));
        sky.SetFloat("_Exposure", 1.25f);
        EditorUtility.SetDirty(sky);
        m["Ciel"] = sky;
        return m;
    }

    // ---------------------------------------------------------------- maillages
    class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<List<int>> sub = new List<List<int>>();
        public MeshBuilder(int subCount) { for (int i = 0; i < subCount; i++) sub.Add(new List<int>()); }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, int s = 0)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c);
            sub[s].Add(i); sub[s].Add(i + 1); sub[s].Add(i + 2);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int s = 0) { Tri(a, b, c, s); Tri(a, c, d, s); }
        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.subMeshCount = sub.Count;
            for (int i = 0; i < sub.Count; i++) mesh.SetTriangles(sub[i], i);
            mesh.RecalculateNormals();   // sommets non partagÃ©s â†’ facettes
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static Mesh SaveMesh(Mesh mesh)
    {
        string path = $"{ModelDir}/{mesh.name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Dictionary<string, Mesh> BuildMeshes()
    {
        var d = new Dictionary<string, Mesh>();
        d["Ile"] = SaveMesh(IslandMesh());
        d["Rocher_A"] = SaveMesh(RockMesh("Rocher_A", 11, 1f, 0.85f));
        d["Rocher_B"] = SaveMesh(RockMesh("Rocher_B", 23, 1f, 0.8f));
        d["Rocher_C"] = SaveMesh(RockMesh("Rocher_C", 37, 1f, 0.9f));
        d["Tronc"] = SaveMesh(TrunkMesh());
        d["Palme"] = SaveMesh(LeafMesh());
        d["NoixCoco"] = SaveMesh(RockMesh("NoixCoco", 5, 0.12f, 1f));
        d["Toit"] = SaveMesh(RoofMesh());
        d["Poteau"] = SaveMesh(Prism("Poteau", 6, 0.09f, 0.08f, 1f));
        return d;
    }

    static Mesh IslandMesh()
    {
        // sous-maillages : 0 sable, 1 herbe, 2 herbe foncÃ©e (pentes)
        var mb = new MeshBuilder(3);
        const float half = 36f;
        const int n = 40;
        float cell = 2f * half / n;
        var rnd = new System.Random(7);
        var p = new Vector3[n + 1, n + 1];
        for (int z = 0; z <= n; z++)
        for (int x = 0; x <= n; x++)
        {
            float px = -half + x * cell, pz = -half + z * cell;
            if (x > 0 && x < n && z > 0 && z < n)
            {
                px += (float)(rnd.NextDouble() - 0.5) * cell * 0.5f;
                pz += (float)(rnd.NextDouble() - 0.5) * cell * 0.5f;
            }
            p[x, z] = new Vector3(px, Height(px, pz), pz);
        }
        void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            if (a.y < -2.6f && b.y < -2.6f && c.y < -2.6f) return; // fond invisible
            float avg = (a.y + b.y + c.y) / 3f;
            Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
            int s = avg < 0.75f ? 0 : (nrm.y < 0.82f ? 2 : 1);
            mb.Tri(a, b, c, s);
        }
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            var a = p[x, z]; var b = p[x + 1, z]; var c = p[x, z + 1]; var dd = p[x + 1, z + 1];
            if (((x + z) & 1) == 0) { Add(a, c, dd); Add(a, dd, b); }
            else { Add(a, c, b); Add(b, c, dd); }
        }
        return mb.ToMesh("Ile");
    }

    static Mesh RockMesh(string name, int seed, float radius = 1f, float squash = 0.7f)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var verts = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        int[] f =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
        };
        var rnd = new System.Random(seed);
        for (int i = 0; i < verts.Count; i++)
        {
            float k = radius * (0.8f + 0.3f * (float)rnd.NextDouble());
            var vv = verts[i].normalized * k;
            vv.y *= squash;
            verts[i] = vv;
        }
        var mb = new MeshBuilder(1);
        for (int i = 0; i < f.Length; i += 3) mb.Tri(verts[f[i]], verts[f[i + 1]], verts[f[i + 2]]);
        return mb.ToMesh(name);
    }

    static Mesh Prism(string name, int sides, float r0, float r1, float h)
    {
        var mb = new MeshBuilder(1);
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
            var b0 = new Vector3(Mathf.Cos(a0) * r0, 0, Mathf.Sin(a0) * r0);
            var b1 = new Vector3(Mathf.Cos(a1) * r0, 0, Mathf.Sin(a1) * r0);
            var t0 = new Vector3(Mathf.Cos(a0) * r1, h, Mathf.Sin(a0) * r1);
            var t1 = new Vector3(Mathf.Cos(a1) * r1, h, Mathf.Sin(a1) * r1);
            mb.Quad(b0, t0, t1, b1);
            mb.Tri(new Vector3(0, h, 0), t1, t0);
        }
        return mb.ToMesh(name);
    }

    static Mesh TrunkMesh()
    {
        // tronc courbÃ© : 6 anneaux hexagonaux le long d'une courbe, hauteur â‰ˆ 5 m
        var mb = new MeshBuilder(1);
        const int sides = 6, rings = 7;
        var ringPts = new Vector3[rings][];
        for (int r = 0; r < rings; r++)
        {
            float t = r / (float)(rings - 1);
            var c = new Vector3(1.2f * t * t, 5f * t, 0f);
            float rad = Mathf.Lerp(0.26f, 0.14f, t);
            ringPts[r] = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides + (r % 2) * 0.25f;
                ringPts[r][s] = c + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
            }
        }
        for (int r = 0; r < rings - 1; r++)
        for (int s = 0; s < sides; s++)
        {
            int s1 = (s + 1) % sides;
            mb.Quad(ringPts[r][s], ringPts[r + 1][s], ringPts[r + 1][s1], ringPts[r][s1]);
        }
        var top = new Vector3(1.2f, 5f, 0f);
        for (int s = 0; s < sides; s++) mb.Tri(top, ringPts[rings - 1][(s + 1) % sides], ringPts[rings - 1][s]);
        return mb.ToMesh("Tronc");
    }

    static Mesh LeafMesh()
    {
        // palme : bande qui s'arque vers le bas le long de +X, double face
        var mb = new MeshBuilder(1);
        const int seg = 5;
        const float len = 3.2f;
        Vector3 Spine(float t) => new Vector3(len * t, 0.9f * t - 2.0f * t * t, 0f);
        float Width(float t) => 0.55f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, t));
        for (int i = 0; i < seg; i++)
        {
            float t0 = i / (float)seg, t1 = (i + 1) / (float)seg;
            var c0 = Spine(t0); var c1 = Spine(t1);
            float w0 = Width(t0), w1 = Width(t1);
            var l0 = c0 + new Vector3(0, -0.12f, w0); var r0 = c0 + new Vector3(0, -0.12f, -w0);
            var l1 = c1 + new Vector3(0, -0.12f, w1); var r1 = c1 + new Vector3(0, -0.12f, -w1);
            // deux pans en V lÃ©ger
            mb.Quad(c0, c1, l1, l0); mb.Quad(c0, l0, l1, c1);
            mb.Quad(c0, r0, r1, c1); mb.Quad(c0, c1, r1, r0);
        }
        return mb.ToMesh("Palme");
    }

    static Mesh RoofMesh()
    {
        // toit Ã  deux pans : largeur 3.6 (X), profondeur 3.2 (Z), hauteur 1.4
        var mb = new MeshBuilder(1);
        float w = 1.8f, dz = 1.6f, h = 1.4f;
        var a = new Vector3(-w, 0, -dz); var b = new Vector3(w, 0, -dz);
        var c = new Vector3(w, 0, dz); var d = new Vector3(-w, 0, dz);
        var ra = new Vector3(-w, h, 0); var rb = new Vector3(w, h, 0);
        mb.Quad(a, ra, rb, b);       // pan avant
        mb.Quad(c, rb, ra, d);       // pan arriÃ¨re
        mb.Tri(a, d, ra);            // pignons
        mb.Tri(b, rb, c);
        mb.Quad(a, b, c, d);         // dessous
        return mb.ToMesh("Toit");
    }

    // ---------------------------------------------------------------- prefabs
    static GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 euler, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        return go;
    }

    static Mesh Cube => Resources.GetBuiltinResource<Mesh>("Cube.fbx");

    static Dictionary<string, GameObject> BuildPrefabs(Dictionary<string, Material> m, Dictionary<string, Mesh> me)
    {
        var d = new Dictionary<string, GameObject>();

        // Palmier
        {
            var root = new GameObject("Palmier");
            Part("Tronc", root.transform, me["Tronc"], m["Tronc"], Vector3.zero, Vector3.zero, Vector3.one);
            var crown = new GameObject("Couronne").transform;
            crown.SetParent(root.transform, false);
            crown.localPosition = new Vector3(1.2f, 5f, 0f);
            for (int i = 0; i < 7; i++)
            {
                float yaw = i * 360f / 7f + (i % 2) * 12f;
                float tilt = (i % 2 == 0) ? -8f : 6f;
                Part("Palme" + i, crown, me["Palme"], m["Palme"], Vector3.zero, new Vector3(0, yaw, tilt), Vector3.one * (i % 2 == 0 ? 1f : 0.85f));
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Part("NoixCoco" + i, crown, me["NoixCoco"], m["NoixCoco"], new Vector3(Mathf.Cos(a) * 0.22f, -0.25f, Mathf.Sin(a) * 0.22f), Vector3.zero, Vector3.one * 1.4f);
            }
            d["Palmier"] = SavePrefab(root);
        }

        // Rochers (3 variantes)
        foreach (var key in new[] { "Rocher_A", "Rocher_B", "Rocher_C" })
        {
            var root = new GameObject(key);
            Part("Mesh", root.transform, me[key], m["Rocher"], Vector3.zero, Vector3.zero, Vector3.one);
            d[key] = SavePrefab(root);
        }

        // Cabane sur pilotis
        {
            var root = new GameObject("Cabane");
            var t = root.transform;
            float fy = 0.8f; // hauteur du plancher
            foreach (var px in new[] { -1.3f, 1.3f })
            foreach (var pz in new[] { -1.1f, 1.1f })
                Part("Pilotis", t, me["Poteau"], m["BoisFonce"], new Vector3(px, -0.6f, pz), Vector3.zero, new Vector3(1.6f, fy + 0.6f, 1.6f));
            Part("Plancher", t, Cube, m["BoisFonce"], new Vector3(0, fy, 0.3f), Vector3.zero, new Vector3(3.2f, 0.15f, 3.2f));
            Part("Murs", t, Cube, m["Bois"], new Vector3(0, fy + 0.9f, 0), Vector3.zero, new Vector3(2.8f, 1.7f, 2.4f));
            Part("Porte", t, Cube, m["BoisFonce"], new Vector3(0.4f, fy + 0.65f, 1.21f), Vector3.zero, new Vector3(0.7f, 1.2f, 0.04f));
            Part("Fenetre", t, Cube, m["BoisFonce"], new Vector3(1.41f, fy + 1.05f, 0), Vector3.zero, new Vector3(0.04f, 0.5f, 0.6f));
            Part("Toit", t, me["Toit"], m["Toit"], new Vector3(0, fy + 1.75f, 0), Vector3.zero, Vector3.one);
            // escalier
            for (int i = 0; i < 3; i++)
                Part("Marche" + i, t, Cube, m["BoisFonce"], new Vector3(0.4f, fy - 0.22f - i * 0.25f, 2.05f + i * 0.28f), Vector3.zero, new Vector3(0.8f, 0.08f, 0.3f));
            d["Cabane"] = SavePrefab(root);
        }
        return d;
    }

    static GameObject SavePrefab(GameObject root)
    {
        var path = $"{PrefabDir}/{root.name}.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- scÃ¨ne
    static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static void BuildScene(Dictionary<string, Material> m, Dictionary<string, Mesh> me, Dictionary<string, GameObject> pf)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Soleil
        var sunGo = new GameObject("Soleil");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.85f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;
        sunGo.transform.rotation = Quaternion.Euler(42f, -40f, 0f);

        // Ciel, ambiance, brouillard
        RenderSettings.skybox = m["Ciel"];
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.75f, 0.90f);
        RenderSettings.ambientEquatorColor = new Color(0.60f, 0.68f, 0.70f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.38f, 0.36f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.70f, 0.86f, 0.93f);
        RenderSettings.fogStartDistance = 70f;
        RenderSettings.fogEndDistance = 320f;

        // ÃŽle
        var ile = new GameObject("Ile");
        ile.AddComponent<MeshFilter>().sharedMesh = me["Ile"];
        ile.AddComponent<MeshRenderer>().sharedMaterials = new[] { m["Sable"], m["Herbe"], m["HerbeFoncee"] };

        // Mer : disque animÃ© prÃ¨s de l'Ã®le + grand plan statique jusqu'Ã  l'horizon
        var mer = new GameObject("Mer");
        mer.AddComponent<MeshFilter>();
        var merR = mer.AddComponent<MeshRenderer>();
        merR.sharedMaterial = m["Eau"];
        merR.shadowCastingMode = ShadowCastingMode.Off;
        var waves = mer.AddComponent<OceanWaves>();
        waves.size = 180f; waves.resolution = 72; waves.amplitude = 0.22f; waves.wavelength = 12f; waves.speed = 1.3f;

        var large = new GameObject("MerLointaine");
        large.transform.position = new Vector3(0, -0.12f, 0);
        large.transform.localScale = new Vector3(160f, 1f, 160f); // plan 10 m â†’ 1600 m
        large.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Plane.fbx");
        var lr = large.AddComponent<MeshRenderer>();
        lr.sharedMaterial = m["Eau"];
        lr.shadowCastingMode = ShadowCastingMode.Off;

        // DÃ©cor
        var deco = new GameObject("Decor").transform;
        Vector3 OnGround(float x, float z, float sink = 0.05f) => new Vector3(x, Height(x, z) - sink, z);

        var palms = new (float x, float z, float yaw, float s)[]
        {
            (-14f, 6f, 160f, 1.0f), (-12f, 10f, 120f, 0.85f), (-6f, 15f, 70f, 1.1f),
            (12f, 12f, 20f, 0.95f), (15f, 7f, -10f, 1.05f), (-15f, -6f, 200f, 0.9f),
            (-8f, -14f, 250f, 1.0f), (8f, -15f, 300f, 0.9f), (-3f, 4f, 40f, 0.8f),
        };
        foreach (var pl in palms) Place(pf["Palmier"], deco, OnGround(pl.x, pl.z), pl.yaw, pl.s);

        var rocks = new (string k, float x, float z, float yaw, float s)[]
        {
            ("Rocher_A", 18f, -2f, 10f, 1.6f), ("Rocher_B", 19.5f, 0.5f, 80f, 0.9f), ("Rocher_C", 17f, -4.5f, 140f, 0.7f),
            ("Rocher_B", -19f, -1f, 30f, 1.3f), ("Rocher_C", -10f, -17f, 200f, 1.1f), ("Rocher_A", 4f, -9f, 60f, 1.2f),
            ("Rocher_C", 9f, 1f, 300f, 0.8f), ("Rocher_A", 24f, 9f, 0f, 2.2f), ("Rocher_B", -23f, 14f, 120f, 1.8f),
            ("Rocher_C", 2f, 19f, 90f, 1.0f),
        };
        foreach (var r in rocks) Place(pf[r.k], deco, OnGround(r.x, r.z, 0.08f * r.s * 1.5f), r.yaw, r.s * 1.5f);

        // Cabane sur le plateau, porte tournÃ©e vers la plage ouest
        Place(pf["Cabane"], deco, OnGround(-5f, -3f, 0f), -60f, 1.4f);

        // CamÃ©ra
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 800f;
        var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpCam.renderPostProcessing = false;
        camGo.AddComponent<AudioListener>();
        var orbit = camGo.AddComponent<OrbitCamera>();
        orbit.target = ile.transform;
        orbit.targetOffset = new Vector3(0, 1.5f, 0);
        orbit.yaw = 210f; orbit.pitch = 20f; orbit.distance = 42f;
        camGo.transform.position = new Vector3(20f, 16f, 35f);
        camGo.transform.LookAt(new Vector3(0, 1.5f, 0));

        EditorSceneManager.SaveScene(scene, ScenePath);

        // ScÃ¨ne en tÃªte des Build Settings
        var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
        foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void ConfigureShadows()
    {
        // Distance d'ombre suffisante pour la camÃ©ra orbitale (jusqu'Ã  ~70 m)
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets" }))
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset == null) continue;
            asset.shadowDistance = 90f;
            EditorUtility.SetDirty(asset);
        }
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
    }
}
