#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Nordschleife.EditorTools
{
    /// <summary>
    /// Szerkesztői menü: Nordschleife / Pálya felépítése.
    /// Létrehoz (vagy újraépít) egy "Nordschleife" GameObjectet, felépíti a pályát,
    /// és a mesh-eket assetként menti az Assets/Nordschleife/Generated mappába,
    /// hogy a jelenet mentésekor ne a scene fájlba kerüljenek.
    /// </summary>
    public static class TrackBuilderMenu
    {
        const string RootFolder = "Assets/Nordschleife";
        const string DataPath = RootFolder + "/Data/nordschleife_track.json";
        const string GenFolder = RootFolder + "/Generated";

        [MenuItem("Nordschleife/Pálya felépítése")]
        public static void BuildTrack()
        {
            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            if (json == null)
            {
                EditorUtility.DisplayDialog("Nordschleife",
                    $"Nem található a pályaadat:\n{DataPath}\n\n" +
                    "Másold be az Assets/Nordschleife mappát a projekt Assets mappájába.", "OK");
                return;
            }

            if (!AssetDatabase.IsValidFolder(GenFolder))
                AssetDatabase.CreateFolder(RootFolder, "Generated");

            TrackBuilder builder = FindBuilder();
            if (builder == null)
            {
                var go = new GameObject("Nordschleife");
                Undo.RegisterCreatedObjectUndo(go, "Nordschleife létrehozása");
                builder = go.AddComponent<TrackBuilder>();
            }

            builder.trackJson = json;
            if (builder.roadMaterial == null)
                builder.roadMaterial = GetOrCreateRoadMaterial();

            Rebuild(builder);

            Selection.activeGameObject = builder.gameObject;
            EditorGUIUtility.PingObject(builder.gameObject);
            Debug.Log($"Nordschleife: a pálya felépült, mesh-ek mentve ide: {GenFolder}");
        }

        [MenuItem("Nordschleife/Generált mesh-ek és anyag törlése")]
        public static void ClearGenerated()
        {
            if (!AssetDatabase.IsValidFolder(GenFolder)) return;
            if (!EditorUtility.DisplayDialog("Nordschleife",
                    $"Töröljem a(z) {GenFolder} mappa tartalmát?\nA jelenetben lévő pálya elveszíti a mesh-eit.", "Törlés", "Mégse"))
                return;
            AssetDatabase.DeleteAsset(GenFolder);
            AssetDatabase.Refresh();
        }

        /// <summary>Újraépíti a pályát és assetként menti a mesh-eket.</summary>
        public static void Rebuild(TrackBuilder builder)
        {
            builder.Build();
            SaveMeshes(builder.gameObject);
            EditorUtility.SetDirty(builder);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
        }

        static TrackBuilder FindBuilder()
        {
            TrackBuilder[] all = Object.FindObjectsByType<TrackBuilder>(FindObjectsSortMode.None);
            foreach (TrackBuilder b in all)
                if (b.gameObject.name == "Nordschleife") return b;
            return all.Length > 0 ? all[0] : null;
        }

        static void SaveMeshes(GameObject root)
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null || AssetDatabase.Contains(mesh)) continue;

                string path = GenFolder + "/" + mesh.name + ".asset";
                Mesh asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (asset == null)
                {
                    AssetDatabase.CreateAsset(mesh, path);
                }
                else
                {
                    EditorUtility.CopySerialized(mesh, asset);   // meglévő asset felülírása helyben
                    Object.DestroyImmediate(mesh);
                    mf.sharedMesh = asset;
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static Material GetOrCreateRoadMaterial()
        {
            string path = GenFolder + "/Road.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader shader = null;
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp != null)
            {
                string typeName = rp.GetType().Name;
                if (typeName.Contains("Universal")) shader = Shader.Find("Universal Render Pipeline/Lit");
                else if (typeName.Contains("HDRenderPipeline")) shader = Shader.Find("HDRP/Lit");
            }
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;

            mat = new Material(shader) { name = "Road" };
            mat.color = new Color(0.16f, 0.16f, 0.17f);          // sötét aszfalt
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            else if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.35f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }

    [CustomEditor(typeof(TrackBuilder))]
    public class TrackBuilderInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var builder = (TrackBuilder)target;
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Pálya felépítése"))
                    TrackBuilderMenu.Rebuild(builder);
                if (GUILayout.Button("Törlés"))
                {
                    builder.Clear();
                    EditorUtility.SetDirty(builder);
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
                }
            }
            EditorGUILayout.HelpBox(
                "A menüből is elérhető: Nordschleife / Pálya felépítése. " +
                "A generált mesh-ek az Assets/Nordschleife/Generated mappába kerülnek. " +
                "A geometria módosítása után (szélesség, magasság) kattints újra a felépítésre.",
                MessageType.Info);
        }
    }
}
#endif
