using ArrowGo.Audio;
using ArrowGo.Gameplay;
using ArrowGo.Monetization;
using ArrowGo.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowGo.Core
{
    /// <summary>
    /// Root scene bootstrapper creating a single clean non-duplicated manager hierarchy,
    /// configuring adaptive refresh rate frame pacing (60/90/120 Hz), portrait orientation,
    /// release log suppression, and initializing gameplay + ads + billing cleanly.
    /// </summary>
    public sealed class AppBootstrap : MonoBehaviour
    {
        private static AppBootstrap _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureBootstrapExists()
        {
            // Enforce portrait mobile orientation, multi-touch pinch zoom, and strip debug logs in release
            Input.multiTouchEnabled = true;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToPortraitUpsideDown = false;

#if !UNITY_EDITOR
            Debug.unityLogger.logEnabled = Debug.isDebugBuild;
#endif
            ConfigureAdaptiveFrameRate();

            if (_instance != null) return;
            if (FindFirstObjectByType<AppBootstrap>() != null) return;

            var go = new GameObject("ArrowGoAppRoot");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AppBootstrap>();
        }

        private static void ConfigureAdaptiveFrameRate()
        {
            QualitySettings.vSyncCount = 0;
            double displayHz = Screen.currentResolution.refreshRateRatio.value;
            int target = displayHz >= 115.0 ? 120 : (displayHz >= 85.0 ? 90 : 60);
            Application.targetFrameRate = target;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            Camera cam = EnsureMainCamera();
            EnsureEventSystem();

            var audioMgr = gameObject.AddComponent<AudioHapticsManager>();
            var adMgr = gameObject.AddComponent<AdManager>();
            var billingMgr = gameObject.AddComponent<BillingManager>();
            var boardCtrl = gameObject.AddComponent<BoardController>();
            var gameCtrl = gameObject.AddComponent<GameController>();
            var uiMgr = gameObject.AddComponent<UIManager>();

            boardCtrl.Initialize(cam);
            gameCtrl.Bootstrap(boardCtrl, audioMgr, adMgr, billingMgr);
            uiMgr.Initialize(gameCtrl);
        }

        private static Camera EnsureMainCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            if (cam.GetComponent<AudioListener>() == null)
                cam.gameObject.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = GameConstants.Hex("#EDF1FA");
            cam.nearClipPlane = -50f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.allowHDR = false;
            cam.allowMSAA = true;
            return cam;
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var esGo = new GameObject("EventSystem");
            DontDestroyOnLoad(esGo);
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }
    }
}
