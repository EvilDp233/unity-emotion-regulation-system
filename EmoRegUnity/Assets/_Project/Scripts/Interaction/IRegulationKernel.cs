using System;
using UnityEngine;

namespace EmoReg
{
    public sealed class RegulationContext
    {
        public SessionContext session;
        public RegulationRouteConfig route;
        public ArtCatalog artCatalog;
        public Transform stageRoot;
        public Transform playerTransform;
        public ThirdPersonMotor playerMotor;
        public OrbitCameraController cameraController;
        public Camera mainCamera;
        public FlowerFairyController flowerFairy;
        public AtmosphereBlender atmosphere;
        public OpenWorldAtmosphereController openWorldAtmosphere;
        public Terrain openWorldTerrain;
        public EmotionResonanceVfxRig vfxRig;
        public AudioClip scenicMusic;
        public Action<string> ShowFairyMessage;
        public Action<string, string[], Action<int>> ShowReflectionModal;
        public Action<string, string, string> LogInteraction;
        public Action PlaySoftChime;

        public bool IsOpenWorld => openWorldTerrain != null;

        public void SetAtmosphereProgress(float progress01)
        {
            float p = Mathf.Clamp01(progress01);
            atmosphere?.SetTargetProgress(p);
            openWorldAtmosphere?.SetRegulationProgress(p);
        }

        public float SampleGroundHeight(Vector3 worldPos, bool preferWalkableDeck = false)
        {
            if (openWorldTerrain == null) return worldPos.y;
            float terrainY = openWorldTerrain.SampleHeight(worldPos) + openWorldTerrain.transform.position.y;
            if (!preferWalkableDeck) return terrainY;

            const float waterLevel = 12.6f;
            float castStartY = Mathf.Max(terrainY, waterLevel + 2.5f) + 4f;
            RaycastHit[] hits = Physics.RaycastAll(
                new Vector3(worldPos.x, castStartY, worldPos.z),
                Vector3.down,
                14f,
                ~0,
                QueryTriggerInteraction.Ignore);

            float bestY = terrainY;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (playerTransform != null && (col.transform == playerTransform || col.transform.IsChildOf(playerTransform)))
                {
                    continue;
                }

                if (hits[i].normal.y >= 0.7f && hits[i].point.y > bestY && hits[i].point.y <= waterLevel + 3.0f)
                {
                    bestY = hits[i].point.y;
                }
            }

            if (bestY < waterLevel + 0.45f &&
                worldPos.x >= 109f && worldPos.x <= 139f &&
                worldPos.z >= 196f && worldPos.z <= 204f)
            {
                bestY = waterLevel + 0.72f;
            }

            return bestY;
        }

        public Vector3 ResolveSpawnLocalPosition(Vector3 localOffset, float heightAboveGround = 0f, bool preferWalkableDeck = false)
        {
            if (openWorldTerrain == null || stageRoot == null)
            {
                return localOffset;
            }

            Vector3 worldGuess = stageRoot.TransformPoint(new Vector3(localOffset.x, 0f, localOffset.z));
            float groundY = SampleGroundHeight(worldGuess, preferWalkableDeck);
            Vector3 snappedWorld = new Vector3(worldGuess.x, groundY + heightAboveGround, worldGuess.z);
            return stageRoot.InverseTransformPoint(snappedWorld);
        }
    }

    public interface IRegulationKernel
    {
        string ObjectiveTitle { get; }
        string ObjectiveDetail { get; }
        string ContextPrompt { get; }
        float Progress { get; }
        int CompletedCount { get; }
        int TotalCount { get; }
        bool IsCompleted { get; }
        bool IsBlockingMovement { get; }
        Transform ActiveWaypoint { get; }

        void Initialize(RegulationContext ctx);
        void Tick(float deltaTime, bool interactPressed, GameObject clickedObject);
        void ForceAdvanceStepForTest();
        void Cleanup();
    }
}
