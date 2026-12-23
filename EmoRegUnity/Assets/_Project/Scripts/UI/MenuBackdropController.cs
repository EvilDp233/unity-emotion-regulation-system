using System.Collections.Generic;
using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Soft 3D morning meadow backdrop with hovering Flower Fairy on 00_Bootstrap_Menu.unity.
    /// </summary>
    public sealed class MenuBackdropController : MonoBehaviour
    {
        public AppConfigRegistry configRegistry;
        private readonly List<Material> ownedMaterials = new List<Material>();

        private void Start()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.66f, 0.82f, 0.86f);
                cam.transform.position = new Vector3(0f, 2.2f, -6.5f);
                cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            }

            Material groundMat = OwnMat(new Color(0.28f, 0.48f, 0.32f));
            Material trunkMat = OwnMat(new Color(0.34f, 0.25f, 0.18f));
            Material leafMat = OwnMat(new Color(0.25f, 0.53f, 0.35f));

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "MenuMeadowGround";
            ground.transform.SetParent(transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 6f);
            ground.transform.localScale = new Vector3(50f, 1f, 50f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            Vector3[] treeSpots =
            {
                new Vector3(-7f, 0f, 6f), new Vector3(7.5f, 0f, 7f),
                new Vector3(-11f, 0f, 12f), new Vector3(11f, 0f, 13f),
                new Vector3(-4f, 0f, 15f), new Vector3(4.5f, 0f, 16f)
            };
            for (int i = 0; i < treeSpots.Length; i++)
            {
                var tree = new GameObject("MenuTree_" + i);
                tree.transform.SetParent(transform, false);
                tree.transform.localPosition = treeSpots[i];

                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                trunk.transform.localScale = new Vector3(0.4f, 1.8f, 0.4f);
                trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

                var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                canopy.transform.SetParent(tree.transform, false);
                canopy.transform.localPosition = new Vector3(0f, 3.8f, 0f);
                canopy.transform.localScale = new Vector3(2.8f, 2.5f, 2.8f);
                canopy.GetComponent<Renderer>().sharedMaterial = leafMat;
            }

            var fairyGo = new GameObject("MenuFlowerFairy");
            fairyGo.transform.SetParent(transform, false);
            var fairy = fairyGo.AddComponent<FlowerFairyController>();
            ArtCatalog catalog = configRegistry != null ? configRegistry.artCatalog : null;
            fairy.Initialize(catalog, new Vector3(3.2f, 1.95f, -0.5f), FairyBehaviorMode.MenuIdle);
        }

        private Material OwnMat(Color color)
        {
            Material m = ArtSlotResolver.CreateUrpLitMaterial(color, 0.14f);
            ownedMaterials.Add(m);
            return m;
        }

        private void OnDestroy()
        {
            foreach (Material m in ownedMaterials) if (m != null) Destroy(m);
            ownedMaterials.Clear();
        }
    }
}
