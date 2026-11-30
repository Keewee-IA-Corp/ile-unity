using UnityEngine;

/// <summary>
/// Océan low-poly : grille à facettes (sommets non partagés) animée sur le CPU par une somme de sinus.
/// Léger et compatible WebGL (aucun shader personnalisé, aucune compute).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class OceanWaves : MonoBehaviour
{
    public float size = 600f;
    public int resolution = 60;               // cellules par côté
    public float amplitude = 0.18f;
    public float wavelength = 14f;
    public float speed = 1.2f;

    Mesh _mesh;
    Vector3[] _base;
    Vector3[] _verts;

    void OnEnable() { Build(); }

    void OnDisable()
    {
        if (_mesh != null)
        {
            if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh);
            _mesh = null;
        }
    }

    void Build()
    {
        int n = Mathf.Max(2, resolution);
        float cell = size / n;
        float half = size * 0.5f;
        int triCount = n * n * 2;
        _base = new Vector3[triCount * 3];
        var tris = new int[triCount * 3];
        int v = 0;
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            Vector3 a = new Vector3(x * cell - half, 0, z * cell - half);
            Vector3 b = a + new Vector3(cell, 0, 0);
            Vector3 c = a + new Vector3(0, 0, cell);
            Vector3 d = a + new Vector3(cell, 0, cell);
            bool flip = ((x + z) & 1) == 0;
            if (flip)
            {
                _base[v++] = a; _base[v++] = c; _base[v++] = d;
                _base[v++] = a; _base[v++] = d; _base[v++] = b;
            }
            else
            {
                _base[v++] = a; _base[v++] = c; _base[v++] = b;
                _base[v++] = b; _base[v++] = c; _base[v++] = d;
            }
        }
        for (int i = 0; i < tris.Length; i++) tris[i] = i;
        _verts = (Vector3[])_base.Clone();

        _mesh = new Mesh { name = "OceanMesh", hideFlags = HideFlags.DontSave };
        _mesh.MarkDynamic();
        _mesh.vertices = _verts;
        _mesh.triangles = tris;
        Animate(0f);
        GetComponent<MeshFilter>().sharedMesh = _mesh;
    }

    void Update()
    {
        if (!Application.isPlaying || _mesh == null) return;
        Animate(Time.time);
    }

    void Animate(float t)
    {
        float k = 2f * Mathf.PI / Mathf.Max(0.1f, wavelength);
        for (int i = 0; i < _base.Length; i++)
        {
            Vector3 p = _base[i];
            float h = Mathf.Sin(p.x * k + t * speed)
                    + 0.6f * Mathf.Sin((p.x * 0.6f + p.z * 0.8f) * k * 1.3f + t * speed * 1.4f)
                    + 0.4f * Mathf.Sin(p.z * k * 0.7f - t * speed * 0.8f);
            p.y = h * amplitude * 0.5f;
            _verts[i] = p;
        }
        _mesh.vertices = _verts;
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
    }
}
