#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DripKings.EditorTools
{
    // Visual-only district preview. Never saves or alters the existing race scene.
    public static class DistrictVisualPreview
    {
        [MenuItem("Drip Kings/MVP/Preview District Roads")]
        public static void Preview()
        {
            if (EditorSceneManager.GetActiveScene().name != "DripKings_MVP_Test")
                throw new System.InvalidOperationException("Open the MVP race scene first.");
            if (GameObject.Find("District Visual Preview") != null) return;
            var root = new GameObject("District Visual Preview");
            Undo.RegisterCreatedObjectUndo(root, "Preview district");
            var asphalt = new Color(0.16f, 0.17f, 0.19f);
            var stripe = new Color(0.92f, 0.78f, 0.25f);
            Add(root.transform, "West straight", new Vector3(0, 0.025f, -5), new Vector3(12, 0.05f, 60), asphalt);
            Add(root.transform, "North straight", new Vector3(12.5f, 0.025f, 15), new Vector3(25, 0.05f, 12), asphalt);
            Add(root.transform, "East straight", new Vector3(25, 0.025f, 2.5f), new Vector3(12, 0.05f, 37), asphalt);
            for (int z = -29; z < 10; z += 5)
                Add(root.transform, "West lane marking", new Vector3(0, 0.06f, z), new Vector3(0.15f, 0.02f, 2), stripe);
            for (int x = 7; x < 20; x += 5)
                Add(root.transform, "North lane marking", new Vector3(x, 0.06f, 15), new Vector3(2, 0.02f, 0.15f), stripe);
            for (int z = -12; z < 9; z += 5)
                Add(root.transform, "East lane marking", new Vector3(25, 0.06f, z), new Vector3(0.15f, 0.02f, 2), stripe);
            Debug.Log("District preview created; original checkpoint and vehicle objects unchanged. Undo to remove.");
        }

        private static void Add(Transform parent, string name, Vector3 position, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            var renderer = part.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
#endif
