using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace EmoReg
{
    /// <summary>
    /// Persistent root state machine orchestrating the complete emotion regulation closed loop:
    /// MainHub -> Setup -> IEmotionRecognizer -> PANAS Pre -> RouteSelection -> Scene (01..04) -> PANAS Post -> Result -> 3-CSV Save.
    /// </summary>
    public sealed class AppFlowController : MonoBehaviour
    {
        public const string MenuSceneName = "00_Bootstrap_Menu";

        public static AppFlowController Instance { get; private set; }

        public AppConfigRegistry configRegistry;
        public AppState CurrentState { get; private set; } = AppState.MainHub;
        public SessionContext Session { get; } = new SessionContext();
        public RegulationStageController ActiveStage { get; private set; }

        private AppUiManager ui;
        private bool isLoadingScene;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (configRegistry == null)
            {
                configRegistry = Resources.Load<AppConfigRegistry>("EmoReg/AppConfigRegistry");
            }

            ui = gameObject.AddComponent<AppUiManager>();
            ui.Initialize(this, configRegistry != null ? configRegistry.chineseFont : null);
        }

        private void Start()
        {
            TransitionTo(AppState.MainHub);
        }

        private void Update()
        {
            if (CurrentState == AppState.RegulationPlay && ActiveStage != null)
            {
                ui.UpdateRegulationHud(ActiveStage);

                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    TogglePauseMenu();
                }
            }
        }

        public void TransitionTo(AppState next)
        {
            CurrentState = next;
            ui.RenderState(CurrentState, Session, configRegistry);
        }

        public void RefreshCurrentView()
        {
            ui.RenderState(CurrentState, Session, configRegistry);
        }

        public void StartFormalSetup()
        {
            Session.Reset(RunMode.Formal);
            TransitionTo(AppState.FormalSetup);
        }

        public void StartDemoSetup()
        {
            Session.Reset(RunMode.Demo);
            TransitionTo(AppState.DemoSetup);
        }

        public void OpenRecords()
        {
            TransitionTo(AppState.Records);
        }

        public void EnterRecognitionStep()
        {
            Session.recognitionResult = default;
            TransitionTo(AppState.Recognition);
        }

        public void RunRecognitionNow()
        {
            IEmotionRecognizer recognizer = EmotionRecognizerFactory.Create(Session.recognitionMode);
            Session.recognitionResult = recognizer.Recognize(Session.participantId, Session.manualEmotionHint);
            Session.LogEvent("emotion_recognized", Session.recognitionResult.providerId,
                $"{Session.recognitionResult.EmotionCode}:{Session.recognitionResult.confidence:F2}", false);
            RefreshCurrentView();
        }

        public void ProceedFromRecognitionToPanasPre()
        {
            ui.BeginSurveyTimer();
            TransitionTo(AppState.PanasPre);
        }

        public void CompletePanasPre()
        {
            Session.LogEvent("panas_pre_submit", "panas", $"sec={Session.preSurvey.durationSeconds:F1}", false);
            TransitionTo(AppState.RouteSelection);
        }

        public void StartDirectDemoScene(RegulationRouteConfig route)
        {
            if (route == null) return;
            Session.Reset(RunMode.Demo);
            Session.studyGroup = route.pathId == RegulationPathId.Control_FreeRoam
                ? StudyGroup.Control
                : StudyGroup.Experimental;
            Session.recognitionMode = RecognitionMode.Preset;
            Session.manualEmotionHint = route.primaryEmotion;
            Session.recognitionResult = new PresetEmotionRecognizer().Recognize(Session.participantId, route.primaryEmotion);
            for (int i = 0; i < PanasScaleConfig.ItemCount; i++) Session.preSurvey.answers[i] = 3;
            Session.preSurvey.durationSeconds = 15f;
            LaunchRegulationScene(route);
        }

        public void StartDirectDemoControlScene()
        {
            RegulationRouteConfig ctrlRoute = configRegistry != null
                ? configRegistry.GetRoute(RegulationPathId.Control_FreeRoam)
                : null;
            if (ctrlRoute == null) return;
            Session.Reset(RunMode.Demo);
            Session.studyGroup = StudyGroup.Control;
            Session.recognitionMode = RecognitionMode.Preset;
            Session.manualEmotionHint = EmotionCategory.Happy;
            Session.recognitionResult = new PresetEmotionRecognizer().Recognize(Session.participantId, EmotionCategory.Happy);
            for (int i = 0; i < PanasScaleConfig.ItemCount; i++) Session.preSurvey.answers[i] = 3;
            Session.preSurvey.durationSeconds = 15f;
            LaunchRegulationScene(ctrlRoute);
        }

        public void LaunchRegulationScene(RegulationRouteConfig route)
        {
            if (isLoadingScene || route == null) return;
            Session.selectedPathId = Session.studyGroup == StudyGroup.Control ? RegulationPathId.Control_FreeRoam : route.pathId;
            Session.activeRoute = route;
            StartCoroutine(LoadRegulationSceneRoutine(route));
        }

        private IEnumerator LoadRegulationSceneRoutine(RegulationRouteConfig route)
        {
            isLoadingScene = true;
            string targetScene = route.sceneName;
            if (route.pathId == RegulationPathId.Control_FreeRoam)
            {
                targetScene = Session.recognitionResult.emotion == EmotionCategory.Happy
                    ? "01_Happy_DawnValley"
                    : "03_Sad_RainForest";
            }

            if (configRegistry != null &&
                configRegistry.preferOpenWorldScene &&
                !string.IsNullOrWhiteSpace(configRegistry.openWorldSceneName) &&
                Application.CanStreamedLevelBeLoaded(configRegistry.openWorldSceneName))
            {
                targetScene = configRegistry.openWorldSceneName;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(targetScene, LoadSceneMode.Single);
            while (op != null && !op.isDone)
            {
                yield return null;
            }

            ActiveStage = FindFirstObjectByType<RegulationStageController>();
            if (ActiveStage == null)
            {
                var stageGo = new GameObject("RegulationStageController");
                ActiveStage = stageGo.AddComponent<RegulationStageController>();
            }

            TransitionTo(AppState.RegulationPlay);
            ActiveStage.StartStage(
                Session,
                route,
                configRegistry,
                msg => ui.ShowFairyBubble(msg),
                (prompt, choices, cb) => ui.ShowReflectionModal(prompt, choices, cb),
                OnStageCompleted);

            isLoadingScene = false;
        }

        public void FinishActiveStageEarly()
        {
            if (ActiveStage != null && ActiveStage.IsRunning)
            {
                ActiveStage.CompleteStage("early_finish");
            }
        }

        private void OnStageCompleted()
        {
            ActiveStage = null;
            ui.BeginSurveyTimer();
            TransitionTo(AppState.PanasPost);
        }

        public void CompletePanasPost()
        {
            Session.LogEvent("panas_post_submit", "panas", $"sec={Session.postSurvey.durationSeconds:F1}", false);
            StudyDataRepository.SaveFormalSession(Session, configRegistry.panasConfig);
            TransitionTo(AppState.Result);
        }

        public void TogglePauseMenu()
        {
            if (ActiveStage == null) return;
            if (ActiveStage.IsPaused)
            {
                ActiveStage.IsPaused = false;
                ui.CloseModal();
                return;
            }

            ActiveStage.IsPaused = true;
            Action earlyAction = Session.runMode == RunMode.Demo ? (Action)FinishActiveStageEarly : null;
            ui.ShowPauseModal(
                Session.runMode == RunMode.Formal,
                () => { if (ActiveStage != null) ActiveStage.IsPaused = false; },
                earlyAction,
                ReturnToMainHub);
        }

        public void ReturnToMainHub()
        {
            if (isLoadingScene) return;
            if (ActiveStage != null)
            {
                ActiveStage.IsPaused = false;
                ActiveStage = null;
            }
            StartCoroutine(ReturnToMenuSceneRoutine());
        }

        private IEnumerator ReturnToMenuSceneRoutine()
        {
            isLoadingScene = true;
            if (SceneManager.GetActiveScene().name != MenuSceneName)
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(MenuSceneName, LoadSceneMode.Single);
                while (op != null && !op.isDone) yield return null;
            }
            Session.Reset(RunMode.Formal);
            TransitionTo(AppState.MainHub);
            isLoadingScene = false;
        }
    }
}
