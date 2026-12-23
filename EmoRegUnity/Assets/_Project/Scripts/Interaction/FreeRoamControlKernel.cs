using UnityEngine;

namespace EmoReg
{
    /// <summary>
    /// Control group kernel (Free Exploration): neutral gentle immersion without structured regulation tasks.
    /// </summary>
    public sealed class FreeRoamControlKernel : MonoBehaviour, IRegulationKernel
    {
        private RegulationContext ctx;

        public string ObjectiveTitle => "自由探索（对照组）";
        public string ObjectiveDetail => "按自己的节奏在自然场景中漫步观察，无需完成特定任务。";
        public string ContextPrompt => "WASD 自由漫游 · 右键拖动环视 · 计时结束后自动进入后测";
        public float Progress => 0f;
        public int CompletedCount => 0;
        public int TotalCount => 0;
        public bool IsCompleted => false;
        public bool IsBlockingMovement => false;
        public Transform ActiveWaypoint => null;

        public void Initialize(RegulationContext context)
        {
            ctx = context;
            ctx.ShowFairyMessage?.Invoke("欢迎来到林间，这段时间你可以自由漫步观察。");
        }

        public void Tick(float deltaTime, bool interactPressed, GameObject clickedObject)
        {
            // Intentionally neutral free exploration for matched control group.
        }

        public void ForceAdvanceStepForTest()
        {
            ctx?.LogInteraction?.Invoke("control_roam_tick", "free_roam", "control_observation");
        }

        public void Cleanup()
        {
        }
    }
}
