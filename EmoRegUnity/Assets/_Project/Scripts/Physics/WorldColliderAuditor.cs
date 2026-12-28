using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace EmoReg
{
    /// <summary>
    /// Idempotent scene collider & physics layer auditor for 05_OpenWorld_SylvaRealm and regulation scenes.
    /// - Removes missing MonoBehaviour scripts safely (Editor context).
    /// - Attaches snug trunk-only CapsuleColliders to trees (never blocking canopies, gliding, or camera).
    /// - Attaches accurate MeshColliders / BoxColliders to rocks, cliffs, piers, shrine stones, and lantern posts.
    /// - Applies project layer conventions safely via LayerMask.NameToLayer checks without destructive TagManager edits.
    /// </summary>
    public static class WorldColliderAuditor
    {
        private struct TrunkFit
        {
            public bool valid;
            public Vector3 localCenter;
            public float localRadius;
            public float localHeight;
        }

        private static readonly string[] TreeTokens =
        {
            "broadleaf", "greattree", "conifer", "commontree", "twistedtree", "pine_", "stylizedtree", "oak", "birch"
        };

        private static readonly string[] RockAndPropTokens =
        {
            "cliff", "rock", "boulder", "stone", "shrine", "altar", "arch", "pillar", "ruin",
            "pier", "plank", "beam", "deck", "dock", "bridge", "railing", "post", "lantern", "pedestal"
        };

        private static readonly string[] NonCollidingFoliageTokens =
        {
            "grass", "clover", "fern", "flower", "petal", "mushroom", "bush", "shrub", "godray",
            "firefly", "mote", "wind", "rain", "mist", "particle", "sky", "cloud", "rockpath", "pathstone"
        };

        private static readonly string[] ContainerNamesToSkip =
        {
            "world_forests", "world_rocksandcliffs", "world_pathstones", "world_landmarks",
            "world_dusklake_pier", "world_s2_atmosphere", "world_s2_foregrounddetails",
            "world_fireflygorge_fireflies", "regionanchors", "stylizedenvironmentbackdrop"
        };

        public static string AuditAndAttachSceneColliders(out int treeColliders, out int rockAndPropColliders, out int missingRemoved)
        {
            treeColliders = 0;
            rockAndPropColliders = 0;
            missingRemoved = 0;

            int newlyAddedTrees = 0;
            int newlyAddedRocksProps = 0;
            int foliageLayerAssigned = 0;

            // Resolve optional named layers safely without mutating TagManager.asset
            int layerTerrain = ResolveLayerOrFallback("Terrain", 0);
            int layerFoliage = ResolveLayerOrFallback("FoliageNoCollide", 2);   // Fallback: Ignore Raycast (2)
            int layerWater = ResolveLayerOrFallback("WaterTrigger", 4);         // Fallback: Water (4)
            int layerPlayer = ResolveLayerOrFallback("Player", -1);
            int layerCameraIgnore = ResolveLayerOrFallback("CameraIgnore", 2);  // Fallback: Ignore Raycast (2)
            int layerInteractable = ResolveLayerOrFallback("Interactable", -1);

            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            var processed = new HashSet<GameObject>();
            var trunkMeshCache = new Dictionary<Mesh, TrunkFit>();

            // Pass 1: Clean missing scripts across the entire scene hierarchy
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject go = all[i].gameObject;
#if UNITY_EDITOR
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (count > 0)
                    {
                        missingRemoved += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                    }
#endif
                }
            }

            // Pass 2: Audit Terrain, Player, Water, Trees, Rocks/Props, and Non-Blocking Foliage
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    GameObject go = all[i].gameObject;
                    if (go == null || processed.Contains(go)) continue;

                    // Terrain check
                    if (go.GetComponent<Terrain>() != null)
                    {
                        if (go.GetComponent<TerrainCollider>() == null)
                        {
                            Terrain t = go.GetComponent<Terrain>();
                            var tc = go.AddComponent<TerrainCollider>();
                            tc.terrainData = t.terrainData;
                        }
                        if (layerTerrain > 0) go.layer = layerTerrain;
                        processed.Add(go);
                        continue;
                    }

                    // Skip Player, Companion, Camera, Lights, Audio, Particles, Updrafts, UI
                    if (IsProtectedGameplayObject(go))
                    {
                        if ((go.GetComponent<CharacterController>() != null || go.GetComponent<ThirdPersonMotor>() != null) && layerPlayer >= 0)
                        {
                            SetLayerRecursive(go.transform, layerPlayer, processed);
                        }
                        else
                        {
                            MarkSubtreeProcessed(go.transform, processed);
                        }
                        continue;
                    }

                    string nameLower = go.name.ToLowerInvariant();

                    // Skip pure organizational container objects (their children are visited individually)
                    if (IsContainerNode(go, nameLower))
                    {
                        continue;
                    }

                    // Water surface (must stay non-solid so ThirdPersonMotor can wade in Dusk Lake!)
                    if (nameLower.Contains("water") && !nameLower.Contains("pier"))
                    {
                        go.layer = layerWater;
                        processed.Add(go);
                        continue;
                    }

                    // Floating lake lanterns: keep light & camera-safe without solid CharacterController blocking
                    if (go.GetComponent<LakeFloatingLantern>() != null || nameLower.Contains("lakefloatlantern"))
                    {
                        SetLayerRecursive(go.transform, layerCameraIgnore, processed);
                        continue;
                    }

                    // Decorative ground foliage / flowers / bushes / stepping pavers -> FoliageNoCollide, no blocking collider
                    if (!nameLower.Contains("tree") && ContainsAny(nameLower, NonCollidingFoliageTokens))
                    {
                        SetLayerRecursive(go.transform, layerFoliage, processed);
                        foliageLayerAssigned++;
                        continue;
                    }

                    // Trees: attach ONE snug trunk-only CapsuleCollider at the tree root (never blocking canopy/camera!)
                    if (IsTreeCandidate(go, nameLower))
                    {
                        bool alreadyHad = HasAnyColliderInHierarchy(go.transform);
                        if (!alreadyHad)
                        {
                            if (AttachSnugTreeTrunkCollider(go, nameLower, trunkMeshCache))
                            {
                                newlyAddedTrees++;
                                treeColliders++;
                            }
                        }
                        else
                        {
                            treeColliders++;
                        }

                        // Ensure any separate canopy child without a collider sits on FoliageNoCollide
                        AssignCanopyChildrenLayer(go.transform, layerFoliage);
                        MarkSubtreeProcessed(go.transform, processed);
                        continue;
                    }

                    // Hanging lantern posts: snug post collider ONLY (keep LanternPivot swinging unobstructed!)
                    if (go.GetComponent<SwayingLanternPhysics>() != null || nameLower.Contains("hanginglantern"))
                    {
                        bool alreadyHad = HasAnyColliderExcludingPivot(go.transform);
                        if (!alreadyHad)
                        {
                            if (AttachLanternPostCollider(go))
                            {
                                newlyAddedRocksProps++;
                                rockAndPropColliders++;
                            }
                        }
                        else
                        {
                            rockAndPropColliders++;
                        }
                        MarkSubtreeProcessed(go.transform, processed);
                        continue;
                    }

                    // Solid world rocks, cliffs, piers, shrine stones, arches, lantern pedestals
                    if (IsRockOrSolidPropCandidate(go, nameLower))
                    {
                        if (HasAnyColliderInHierarchy(go.transform))
                        {
                            rockAndPropColliders++;
                            MarkSubtreeProcessed(go.transform, processed);
                            continue;
                        }

                        int addedHere = AttachSolidPropColliders(go);
                        if (addedHere > 0)
                        {
                            newlyAddedRocksProps += addedHere;
                            rockAndPropColliders += addedHere;
                            if (layerInteractable >= 0 && (nameLower.Contains("shrine") || nameLower.Contains("beacon") || nameLower.Contains("pillar")))
                            {
                                go.layer = layerInteractable;
                            }
                        }
                        MarkSubtreeProcessed(go.transform, processed);
                    }
                }
            }

            var sb = new StringBuilder();
            sb.Append($"[WorldColliderAuditor] Scene '{scene.name}' audited: ");
            sb.Append($"treeColliders={treeColliders} (added={newlyAddedTrees}), ");
            sb.Append($"rockAndPropColliders={rockAndPropColliders} (added={newlyAddedRocksProps}), ");
            sb.Append($"missingScriptsRemoved={missingRemoved}, foliageTagged={foliageLayerAssigned}. ");
            sb.Append($"Layers[Terrain={layerTerrain}, FoliageNoCollide={layerFoliage}, WaterTrigger={layerWater}, CameraIgnore={layerCameraIgnore}, Player={layerPlayer}, Interactable={layerInteractable}]");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- Tree Trunk Capsule Fitting

        private static bool AttachSnugTreeTrunkCollider(GameObject treeRoot, string nameLower, Dictionary<Mesh, TrunkFit> cache)
        {
            Renderer[] renderers = treeRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return false;

            // Try exact local-space trunk fit from submesh 0 (M_Bark) of the primary MeshFilter
            MeshFilter primaryMf = treeRoot.GetComponent<MeshFilter>();
            if (primaryMf == null)
            {
                MeshFilter[] allMf = treeRoot.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < allMf.Length; i++)
                {
                    if (allMf[i].sharedMesh != null)
                    {
                        primaryMf = allMf[i];
                        break;
                    }
                }
            }

            bool isGreatTree = nameLower.Contains("greattree");
            bool isConifer = nameLower.Contains("conifer") || nameLower.Contains("pine");

            if (primaryMf != null && primaryMf.sharedMesh != null && primaryMf.transform == treeRoot.transform)
            {
                TrunkFit fit = ComputeOrGetTrunkFit(primaryMf.sharedMesh, isGreatTree, isConifer, cache);
                if (fit.valid)
                {
                    var cap = treeRoot.AddComponent<CapsuleCollider>();
                    cap.direction = 1; // Y-axis vertical trunk
                    cap.center = fit.localCenter;
                    cap.radius = fit.localRadius;
                    cap.height = fit.localHeight;
                    return true;
                }
            }

            // World-bounds fallback (accounts cleanly for any child hierarchy & non-uniform scale)
            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                worldBounds.Encapsulate(renderers[i].bounds);
            }

            float totalHeight = worldBounds.size.y;
            if (totalHeight < 0.8f) return false;

            float worldTrunkHeight = isGreatTree
                ? Mathf.Clamp(totalHeight * 0.36f, 4.0f, 7.2f)
                : Mathf.Clamp(totalHeight * 0.42f, 1.8f, 5.2f);

            float worldTrunkRadius = isGreatTree
                ? Mathf.Clamp(totalHeight * 0.082f, 1.1f, 2.2f)
                : (isConifer
                    ? Mathf.Clamp(totalHeight * 0.036f, 0.20f, 0.52f)
                    : Mathf.Clamp(totalHeight * 0.042f, 0.24f, 0.62f));

            Vector3 worldBaseCenter = new Vector3(
                treeRoot.transform.position.x,
                worldBounds.min.y + worldTrunkHeight * 0.5f,
                treeRoot.transform.position.z);

            Vector3 scale = treeRoot.transform.lossyScale;
            float scaleXZ = Mathf.Max(0.01f, (Mathf.Abs(scale.x) + Mathf.Abs(scale.z)) * 0.5f);
            float scaleY = Mathf.Max(0.01f, Mathf.Abs(scale.y));

            var fallbackCap = treeRoot.AddComponent<CapsuleCollider>();
            fallbackCap.direction = 1;
            fallbackCap.center = treeRoot.transform.InverseTransformPoint(worldBaseCenter);
            fallbackCap.radius = worldTrunkRadius / scaleXZ;
            fallbackCap.height = Mathf.Max((worldTrunkHeight / scaleY), (worldTrunkRadius / scaleXZ) * 2.1f);
            return true;
        }

        private static TrunkFit ComputeOrGetTrunkFit(Mesh mesh, bool isGreatTree, bool isConifer, Dictionary<Mesh, TrunkFit> cache)
        {
            if (cache.TryGetValue(mesh, out TrunkFit cached))
            {
                return cached;
            }

            TrunkFit fit = default;
            Bounds lb = mesh.bounds;
            float meshH = lb.size.y;
            if (meshH < 0.25f)
            {
                cache[mesh] = fit;
                return fit;
            }

            float localTrunkH = isGreatTree ? meshH * 0.36f : meshH * 0.42f;
            float fallbackRadius = isGreatTree ? meshH * 0.082f : (isConifer ? meshH * 0.036f : meshH * 0.042f);

            float measuredRadius = fallbackRadius;
            float centerX = 0f;
            float centerZ = 0f;

            // Sample submesh 0 (M_Bark) trunk cross-section between 12% and 38% height if readable
            if (mesh.isReadable && mesh.subMeshCount >= 2)
            {
                Vector3[] verts = mesh.vertices;
                int[] barkTris = mesh.GetTriangles(0);
                float yLow = lb.min.y + meshH * 0.12f;
                float yHigh = lb.min.y + meshH * 0.38f;

                float sumX = 0f, sumZ = 0f;
                int count = 0;
                for (int i = 0; i < barkTris.Length; i++)
                {
                    Vector3 v = verts[barkTris[i]];
                    if (v.y >= yLow && v.y <= yHigh)
                    {
                        sumX += v.x;
                        sumZ += v.z;
                        count++;
                    }
                }

                if (count >= 6)
                {
                    centerX = sumX / count;
                    centerZ = sumZ / count;

                    float sumDist = 0f;
                    for (int i = 0; i < barkTris.Length; i++)
                    {
                        Vector3 v = verts[barkTris[i]];
                        if (v.y >= yLow && v.y <= yHigh)
                        {
                            float dx = v.x - centerX;
                            float dz = v.z - centerZ;
                            sumDist += Mathf.Sqrt(dx * dx + dz * dz);
                        }
                    }

                    float avgR = sumDist / count;
                    float minR = meshH * 0.022f;
                    float maxR = isGreatTree ? meshH * 0.11f : meshH * 0.068f;
                    measuredRadius = Mathf.Clamp(avgR, minR, maxR);
                }
            }

            fit.valid = true;
            fit.localRadius = Mathf.Max(0.05f, measuredRadius);
            fit.localHeight = Mathf.Max(localTrunkH, fit.localRadius * 2.2f);
            fit.localCenter = new Vector3(centerX, lb.min.y + fit.localHeight * 0.5f, centerZ);

            cache[mesh] = fit;
            return fit;
        }

        // ---------------------------------------------------------------- Solid Props & Lantern Posts

        private static bool AttachLanternPostCollider(GameObject lanternRoot)
        {
            Renderer[] rends = lanternRoot.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return false;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            float h = Mathf.Clamp(b.size.y, 1.0f, 5.0f);
            Vector3 scale = lanternRoot.transform.lossyScale;
            float scaleXZ = Mathf.Max(0.01f, (Mathf.Abs(scale.x) + Mathf.Abs(scale.z)) * 0.5f);
            float scaleY = Mathf.Max(0.01f, Mathf.Abs(scale.y));

            var cap = lanternRoot.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = 0.22f / scaleXZ;
            cap.height = h / scaleY;
            cap.center = lanternRoot.transform.InverseTransformPoint(
                new Vector3(lanternRoot.transform.position.x, b.min.y + h * 0.5f, lanternRoot.transform.position.z));
            return true;
        }

        private static int AttachSolidPropColliders(GameObject propRoot)
        {
            int added = 0;
            MeshFilter[] filters = propRoot.GetComponentsInChildren<MeshFilter>(true);

            if (filters != null && filters.Length > 0)
            {
                for (int i = 0; i < filters.Length; i++)
                {
                    MeshFilter mf = filters[i];
                    if (mf == null || mf.sharedMesh == null) continue;
                    GameObject target = mf.gameObject;
                    if (target.GetComponent<Collider>() != null) continue;

                    string childLower = target.name.ToLowerInvariant();
                    if (childLower.Contains("leaf") || childLower.Contains("leaves") || childLower.Contains("glow") || childLower.Contains("light"))
                    {
                        continue;
                    }

                    Mesh mesh = mf.sharedMesh;
                    Vector3 size = mesh.bounds.size;
                    bool validMesh = mesh.vertexCount >= 3 && size.x > 0.02f && size.y > 0.02f && size.z > 0.02f;
                    uint totalIndices = CountMeshIndices(mesh);

                    if (validMesh && totalIndices >= 3 && totalIndices <= 18000 && !childLower.Contains("plank") && !childLower.Contains("beam"))
                    {
                        var mc = target.AddComponent<MeshCollider>();
                        mc.sharedMesh = mesh;
                        mc.convex = false; // Static world rocks/cliffs/arches support accurate non-convex collision
                        added++;
                    }
                    else
                    {
                        target.AddComponent<BoxCollider>();
                        added++;
                    }
                }
                return added;
            }

            // Renderer without MeshFilter fallback
            if (propRoot.GetComponentInChildren<Renderer>(true) != null && propRoot.GetComponent<Collider>() == null)
            {
                propRoot.AddComponent<BoxCollider>();
                return 1;
            }

            return 0;
        }

        // ---------------------------------------------------------------- Classification Helpers

        private static bool IsProtectedGameplayObject(GameObject go)
        {
            if (go.GetComponent<CharacterController>() != null) return true;
            if (go.GetComponent<ThirdPersonMotor>() != null) return true;
            if (go.GetComponent<HeroAnimatorDriver>() != null) return true;
            if (go.GetComponent<Camera>() != null) return true;
            if (go.GetComponent<Light>() != null) return true;
            if (go.GetComponent<ParticleSystem>() != null) return true;
            if (go.GetComponent<UpdraftZone>() != null) return true;
            if (go.GetComponent<FlowerFairyController>() != null) return true;
            if (go.GetComponent<OpenWorldAtmosphereController>() != null) return true;
            if (go.GetComponent<Canvas>() != null) return true;

            string lower = go.name.ToLowerInvariant();
            bool isHeroAvatar = lower.Contains("hero") && !lower.Contains("tree") && !lower.Contains("landmark");
            return isHeroAvatar || lower.Contains("playerrig") || lower.Contains("flowerfairy") || lower.Contains("postfx");
        }

        private static bool IsContainerNode(GameObject go, string nameLower)
        {
            if (go.GetComponent<Renderer>() != null) return false;
            if (ContainsAny(nameLower, ContainerNamesToSkip)) return true;

            // Empty grouping root whose children are distinct world props/trees
            if (go.transform.childCount > 0 && go.GetComponent<MeshFilter>() == null)
            {
                if (nameLower.StartsWith("world_") || nameLower.EndsWith("_root") || nameLower.EndsWith("container") || nameLower.EndsWith("group"))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsTreeCandidate(GameObject go, string nameLower)
        {
            if (go.GetComponentInChildren<Renderer>(true) == null) return false;
            if (ContainsAny(nameLower, TreeTokens)) return true;
            return nameLower.Contains("tree") && !nameLower.Contains("root") && !nameLower.Contains("forest");
        }

        private static bool IsRockOrSolidPropCandidate(GameObject go, string nameLower)
        {
            if (go.GetComponentInChildren<Renderer>(true) == null) return false;
            return ContainsAny(nameLower, RockAndPropTokens);
        }

        private static bool HasAnyColliderInHierarchy(Transform root)
        {
            return root.GetComponentInChildren<Collider>(true) != null;
        }

        private static bool HasAnyColliderExcludingPivot(Transform root)
        {
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].name.IndexOf("pivot", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void AssignCanopyChildrenLayer(Transform treeRoot, int foliageLayer)
        {
            if (foliageLayer < 0) return;
            Transform[] children = treeRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform ch = children[i];
                if (ch == treeRoot) continue;
                string n = ch.name.ToLowerInvariant();
                if ((n.Contains("canopy") || n.Contains("leaf") || n.Contains("leaves") || n.Contains("foliage") || n.Contains("crown"))
                    && ch.GetComponent<Collider>() == null)
                {
                    ch.gameObject.layer = foliageLayer;
                }
            }
        }

        private static int ResolveLayerOrFallback(string preferredName, int fallbackLayer)
        {
            int idx = LayerMask.NameToLayer(preferredName);
            return idx >= 0 ? idx : fallbackLayer;
        }

        private static void SetLayerRecursive(Transform root, int layer, HashSet<GameObject> processed)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (layer >= 0 && layer < 32)
                {
                    all[i].gameObject.layer = layer;
                }
                processed.Add(all[i].gameObject);
            }
        }

        private static void MarkSubtreeProcessed(Transform root, HashSet<GameObject> processed)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                processed.Add(all[i].gameObject);
            }
        }

        private static uint CountMeshIndices(Mesh mesh)
        {
            if (mesh == null) return 0;
            uint total = 0;
            int subMeshes = mesh.subMeshCount;
            for (int s = 0; s < subMeshes; s++)
            {
                total += mesh.GetIndexCount(s);
            }
            return total;
        }

        private static bool ContainsAny(string text, string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (text.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
