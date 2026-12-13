using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nordschleife
{
    /// <summary>
    /// A Nordschleife pályatestének felépítése a nordschleife_track.json alapján.
    ///
    /// A komponens gyermek GameObject-eket hoz létre (MeshFilter + MeshRenderer,
    /// igény szerint MeshCollider). A pálya zárt kör: T13-tól indul és az óramutató
    /// járásával megegyező irányban halad. A jobb oldal a belső oldal.
    ///
    /// Koordináták: Unity X = kelet, Y = magasság, Z = észak, méterben.
    /// A pontok kb. 5 méterenként követik egymást, így a mesh önmagában is elég
    /// sűrű; külön simításra (splines) nincs szükség.
    /// </summary>
    public class TrackBuilder : MonoBehaviour
    {
        [Header("Adat")]
        public TextAsset trackJson;

        [Header("Geometria")]
        [Tooltip("A pályaszélesség szorzója (1 = az adatfájlban megadott szélesség)")]
        [Range(0.25f, 3f)] public float widthScale = 1f;

        [Tooltip("A magasság szorzója (0 = teljesen vízszintes pálya)")]
        [Range(0f, 2f)] public float verticalScale = 1f;

        [Tooltip("Ha igaz, a legalacsonyabb pont kerül az Y = 0 síkba")]
        public bool zeroAtLowestPoint = true;

        [Tooltip("0 = egyetlen mesh. Különben ennyi pontonként külön GameObject készül (jobb culling)")]
        [Min(0)] public int chunkPoints = 40;

        [Tooltip("Hosszanti UV-ismétlés hossza méterben")]
        [Min(0.1f)] public float uvLength = 10f;

        [Header("Megjelenés")]
        public Material roadMaterial;
        public bool addCollider = true;

        [System.NonSerialized] public TrackData data;

        /// <summary>Felépíti a pályát a beállított JSON-ból.</summary>
        public void Build()
        {
            Clear();

            if (trackJson == null)
            {
                Debug.LogError("TrackBuilder: nincs beállítva a trackJson (TextAsset).", this);
                return;
            }

            data = JsonUtility.FromJson<TrackData>(trackJson.text);
            if (data == null || data.points == null || data.count < 2 || data.stride < 4 ||
                data.points.Length < data.count * data.stride)
            {
                Debug.LogError("TrackBuilder: hibás vagy hiányos pályaadat.", this);
                return;
            }

            int n = data.count;
            int st = data.stride;

            // 1. Középpontok és szélességek beolvasása
            var center = new Vector3[n];
            var width = new float[n];
            float minY = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                int o = i * st;
                float east = data.points[o];
                float north = data.points[o + 1];
                float elev = data.points[o + 2] * verticalScale;
                center[i] = new Vector3(east, elev, north);
                width[i] = Mathf.Max(0.01f, data.points[o + 3] * widthScale);
                minY = Mathf.Min(minY, elev);
            }
            if (zeroAtLowestPoint)
                for (int i = 0; i < n; i++)
                    center[i].y -= minY;

            // 2. Ívhossz, oldalirány és felületi normális
            var dist = new float[n + 1];
            for (int i = 0; i < n; i++)
                dist[i + 1] = dist[i] + Vector3.Distance(center[i], center[(i + 1) % n]);

            var right = new Vector3[n];
            var normal = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 t3 = center[(i + 1) % n] - center[(i - 1 + n) % n];
                Vector3 flat = new Vector3(t3.x, 0f, t3.z);
                if (flat.sqrMagnitude < 1e-8f) flat = Vector3.forward;
                flat.Normalize();
                right[i] = new Vector3(flat.z, 0f, -flat.x);      // észak felé haladva: jobb = kelet

                Vector3 nrm = Vector3.Cross(t3.normalized, right[i]);
                if (nrm.y < 0f) nrm = -nrm;
                normal[i] = nrm.sqrMagnitude > 1e-8f ? nrm.normalized : Vector3.up;
            }

            // 3. Mesh-részek felépítése
            int chunk = chunkPoints > 0 ? chunkPoints : n;
            Material mat = roadMaterial != null ? roadMaterial : CreateFallbackMaterial();
            int parts = 0;
            for (int start = 0; start < n; start += chunk)
            {
                int end = Mathf.Min(start + chunk, n);
                BuildChunk(start, end, center, width, right, normal, dist, mat);
                parts++;
            }

            Debug.Log($"TrackBuilder: {n} pont, {dist[n]:F0} m, {parts} mesh-rész elkészült.", this);
        }

        /// <summary>Törli a felépített gyermek objektumokat.</summary>
        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        void BuildChunk(int start, int end, Vector3[] center, float[] width, Vector3[] right,
                        Vector3[] normal, float[] dist, Material mat)
        {
            int n = center.Length;
            int rings = end - start + 1;              // az utolsó gyűrű a következő rész első pontja
            var verts = new List<Vector3>(rings * 2);
            var normals = new List<Vector3>(rings * 2);
            var tangents = new List<Vector4>(rings * 2);
            var uvs = new List<Vector2>(rings * 2);
            var tris = new List<int>((rings - 1) * 6);

            for (int r = 0; r < rings; r++)
            {
                int i = (start + r) % n;
                float half = width[i] * 0.5f;
                Vector3 c = center[i];
                Vector3 rt = right[i];
                float v = dist[start + r] / uvLength;

                verts.Add(c - rt * half);             // bal oldali él
                verts.Add(c + rt * half);             // jobb oldali él
                normals.Add(normal[i]);
                normals.Add(normal[i]);
                tangents.Add(new Vector4(rt.x, rt.y, rt.z, -1f));
                tangents.Add(new Vector4(rt.x, rt.y, rt.z, -1f));
                uvs.Add(new Vector2(0f, v));
                uvs.Add(new Vector2(1f, v));

                if (r < rings - 1)
                {
                    int a = r * 2;                    // bal i
                    int b = a + 1;                    // jobb i
                    int c2 = a + 2;                   // bal j
                    int d = a + 3;                    // jobb j
                    tris.Add(a); tris.Add(c2); tris.Add(d);     // felülről nézve az óramutató szerint
                    tris.Add(a); tris.Add(d); tris.Add(b);
                }
            }

            var mesh = new Mesh { name = $"Nordschleife_{start:D5}" };
            if (verts.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>
        /// Egyszerű sötét anyag, ha nincs beállítva roadMaterial.
        /// A render pipeline-nak megfelelő shadert választ (URP / HDRP / Built-in).
        /// </summary>
        static Material CreateFallbackMaterial()
        {
            Shader shader = FindPipelineShader();
            return shader != null ? new Material(shader) : null;
        }

        static Shader FindPipelineShader()
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null)
            {
                string typeName = rp.GetType().Name;
                if (typeName.Contains("Universal"))
                {
                    Shader urp = Shader.Find("Universal Render Pipeline/Lit");
                    if (urp != null) return urp;
                }
                else if (typeName.Contains("HDRenderPipeline"))
                {
                    Shader hdrp = Shader.Find("HDRP/Lit");
                    if (hdrp != null) return hdrp;
                }
            }
            Shader standard = Shader.Find("Standard");
            return standard != null ? standard : Shader.Find("Sprites/Default");
        }
    }
}
