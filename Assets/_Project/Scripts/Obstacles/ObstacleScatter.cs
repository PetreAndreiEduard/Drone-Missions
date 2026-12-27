using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace DroneMissions.Obstacles
{
    public class ObstacleScatter : MonoBehaviour
    {
        [Header("Prefabs")]
        [SerializeField] private GameObject treePrefab;
        [SerializeField] private GameObject buildingPrefab;
        [SerializeField] private GameObject birdPrefab;

        [Header("Counts")]
        [SerializeField, Min(0)] private int treeCount = 40;
        [SerializeField, Min(0)] private int buildingCount = 6;
        [SerializeField, Min(0)] private int birdCount = 6;

        [Header("Placement Rules")]
        [SerializeField] private Terrain terrain;
        [SerializeField] private Transform exclusionCenter;
        [SerializeField, Min(0f)] private float exclusionRadius = 30f;
        [SerializeField, Min(0f)] private float edgeMargin = 15f;
        [SerializeField, Range(0f, 60f)] private float maxSlope = 25f;
        [SerializeField, Min(0f)] private float treeRadius = 4f;
        [SerializeField, Min(0f)] private float buildingRadius = 14f;
        [SerializeField, Min(0f)] private float birdMinHeight = 15f;
        [SerializeField, Min(0f)] private float birdMaxHeight = 30f;
        [SerializeField] private int seed = 12345;

        [ContextMenu("Scatter Objects")]
        public void Scatter()
        {
#if UNITY_EDITOR
            ScatterInEditor();
#endif
        }

        [ContextMenu("Clear Objects")]
        public void Clear()
        {
#if UNITY_EDITOR
            ClearInEditor();
#endif
        }

#if UNITY_EDITOR
        private enum PlacementKind
        {
            Building,
            Tree,
            Bird
        }

        private struct PlacedItem
        {
            public Vector3 position;
            public float radius;
            public PlacementKind kind;
        }

        private void ScatterInEditor()
        {
            if (terrain == null)
                terrain = Terrain.activeTerrain;

            if (terrain == null)
            {
                Debug.LogWarning("ObstacleScatter: no terrain assigned or found.");
                return;
            }

            ClearInEditor();

            System.Random random = new System.Random(seed);
            List<PlacedItem> placed = new List<PlacedItem>();

            PlaceGroup(buildingPrefab, buildingCount, buildingRadius, PlacementKind.Building, random, placed);
            PlaceGroup(treePrefab, treeCount, treeRadius, PlacementKind.Tree, random, placed);
            PlaceGroup(birdPrefab, birdCount, 0f, PlacementKind.Bird, random, placed);

            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        private void ClearInEditor()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(transform.GetChild(i).gameObject);

            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        private void PlaceGroup(
            GameObject prefab,
            int count,
            float radius,
            PlacementKind kind,
            System.Random random,
            List<PlacedItem> placed)
        {
            if (prefab == null)
                return;

            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    if (!TryGetPoint(random, kind, radius, placed, out Vector3 position))
                        continue;

                    SpawnInstance(prefab, position, kind, random);
                    placed.Add(new PlacedItem { position = position, radius = radius, kind = kind });
                    break;
                }
            }
        }

        private bool TryGetPoint(
            System.Random random,
            PlacementKind kind,
            float radius,
            List<PlacedItem> placed,
            out Vector3 position)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;

            float x = origin.x + Range(random, edgeMargin, size.x - edgeMargin);
            float z = origin.z + Range(random, edgeMargin, size.z - edgeMargin);
            float groundY = origin.y + terrain.SampleHeight(new Vector3(x, 0f, z));

            position = new Vector3(x, groundY, z);

            if (exclusionCenter != null)
            {
                Vector2 fromCenter = new Vector2(x - exclusionCenter.position.x, z - exclusionCenter.position.z);
                if (fromCenter.magnitude < exclusionRadius)
                    return false;
            }

            if (kind != PlacementKind.Bird)
            {
                float normalizedX = (x - origin.x) / size.x;
                float normalizedZ = (z - origin.z) / size.z;

                if (terrain.terrainData.GetSteepness(normalizedX, normalizedZ) > maxSlope)
                    return false;
            }

            float margin = kind == PlacementKind.Bird ? 6f : 0f;

            foreach (PlacedItem item in placed)
            {
                if (kind == PlacementKind.Bird && item.kind != PlacementKind.Building)
                    continue;

                Vector2 offset = new Vector2(x - item.position.x, z - item.position.z);
                if (offset.magnitude < radius + item.radius + margin)
                    return false;
            }

            return true;
        }

        private void SpawnInstance(GameObject prefab, Vector3 position, PlacementKind kind, System.Random random)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, transform) as GameObject;
            if (instance == null)
                return;

            float yaw = Range(random, 0f, 360f);

            switch (kind)
            {
                case PlacementKind.Tree:
                    instance.transform.localScale = Vector3.one * Range(random, 0.8f, 1.4f);
                    break;

                case PlacementKind.Building:
                    yaw = Mathf.Round(yaw / 90f) * 90f;
                    instance.transform.localScale = new Vector3(
                        Range(random, 0.8f, 1.4f),
                        Range(random, 0.7f, 1.6f),
                        Range(random, 0.8f, 1.4f));
                    break;

                case PlacementKind.Bird:
                    position.y += Range(random, birdMinHeight, birdMaxHeight);
                    break;
            }

            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Undo.RegisterCreatedObjectUndo(instance, "Scatter Objects");
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
#endif
    }
}