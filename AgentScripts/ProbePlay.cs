using UnityEngine;
var mer = GameObject.Find("Mer").GetComponent<MeshFilter>().sharedMesh;
var cam = Camera.main.transform;
float y0 = mer.vertices[5000].y; var c0 = cam.position; int f0 = Time.frameCount;
await Wait.Until(() => Time.frameCount > f0 + 30);
float y1 = mer.vertices[5000].y; var c1 = cam.position;
return $"playing={Application.isPlaying} frames={Time.frameCount - f0} waveY {y0:F3}->{y1:F3} cam {c0}->{c1} camMinY={Mathf.Min(c0.y, c1.y):F1}";
