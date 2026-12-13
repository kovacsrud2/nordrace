#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Nordschleife;

/// <summary>Editorben is létrehozható, menthető pályaelőnézet a Scene nézethez.</summary>
public static class NordschleifeScenePreview
{
    [MenuItem("Nordrace/Generate Scene Preview")]
    public static void Generate()
    {
        var old = GameObject.Find("Nordrace Scene Preview");
        if (old != null) Object.DestroyImmediate(old);
        var asset = Resources.Load<TextAsset>("nordschleife_track");
        if (asset == null) { Debug.LogError("Missing Resources/nordschleife_track.json"); return; }
        var root = new GameObject("Nordrace Scene Preview");
        Undo.RegisterCreatedObjectUndo(root, "Generate Nordrace Scene Preview");
        var road = AssetDatabase.LoadAssetAtPath<Material>("Assets/Nordschleife/Generated/Road.mat");
        if (road == null) { Debug.LogError("Nordschleife/Generated/Road.mat is missing."); Object.DestroyImmediate(root); return; }
        var builder = root.AddComponent<TrackBuilder>();
        builder.trackJson = asset; builder.roadMaterial = road; builder.widthScale = 1; builder.verticalScale = 1; builder.chunkPoints = 40;
        builder.Build();
        var data = JsonUtility.FromJson<TrackData>(asset.text);
        int index = Mathf.Max(0, data.count - 60), offset = index * data.stride;
        var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
        car.name = "NR-01 Rally Car · Scene Preview"; car.transform.SetParent(root.transform);
        car.transform.position = new Vector3(data.points[offset], data.points[offset+2], data.points[offset+1]) + Vector3.up * 1.1f;
        car.transform.localScale = new Vector3(1.9f, .8f, 4.1f);
        var paint = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")); paint.color = new Color(.78f,.12f,.055f); car.GetComponent<Renderer>().sharedMaterial = paint;
        Selection.activeGameObject = root; SceneView.lastActiveSceneView?.FrameSelected();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Nordrace preview created. Save the scene to keep it; use Nordrace > Clear Scene Preview to remove it.");
    }

    [MenuItem("Nordrace/Clear Scene Preview")]
    public static void Clear()
    {
        var root = GameObject.Find("Nordrace Scene Preview");
        if (root != null) { Undo.DestroyObjectImmediate(root); EditorSceneManager.MarkSceneDirty(root.scene); }
    }
}
#endif
