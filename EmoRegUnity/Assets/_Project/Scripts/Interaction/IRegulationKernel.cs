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
        public AudioClip scenicMusic;
        public Action<string> ShowFairyMessage;
        public Action<string, string[], Action<int>> ShowReflectionModal;
        public Action<string, string, string> LogInteraction;
        public Action PlaySoftChime;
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
