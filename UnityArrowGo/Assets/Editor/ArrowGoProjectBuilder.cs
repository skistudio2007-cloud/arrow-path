using System;
using System.IO;
using System.Reflection;
using ArrowGo.Core;
using ArrowGo.Monetization;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ArrowGo.Editor
{
    /// <summary>
    /// Configures project settings, Google Mobile Ads settings, adaptive icons, Android Manifest,
    /// shader inclusions, Main.unity scene, and drives headless APK/AAB builds.
    /// </summary>
    public static class ArrowGoProjectBuilder
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string ManifestPath = "Assets/Plugins/Android/AndroidManifest.xml";

        [MenuItem("ArrowGo/1. Configure Project & Main Scene")]
        public static void ConfigureProjectAndScene()
        {
            ConfigurePlayerAndBuildSettings();
            ConfigureGoogleMobileAdsSettings();
            ConfigureAudioImports();
            ConfigureUiSpriteImports();
            ConfigureIconImportsAndAssignment();
            EnsureAlwaysIncludedShaders();
            WriteCleanAndroidManifest();
            CreateOrUpdateMainScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArrowGoProjectBuilder] Configuration and Main.unity completed successfully.");
        }

        public static void BuildTestingApkArm64()
        {
            ConfigureProjectAndScene();
            Directory.CreateDirectory("../UnityBuilds");
            BuildAndroid(
                buildAppBundle: false,
                architectures: AndroidArchitecture.ARM64,
                isDevelopment: false,
                outputPath: "../UnityBuilds/ArrowGo-testing-arm64.apk");
        }

        public static void BuildTestingApkEmulatorX8664()
        {
            ConfigureProjectAndScene();
            Directory.CreateDirectory("../UnityBuilds");
            BuildAndroid(
                buildAppBundle: false,
                architectures: AndroidArchitecture.X86_64,
                isDevelopment: false,
                outputPath: "../UnityBuilds/ArrowGo-emulator-x86_64.apk");
        }

        public static void BuildReleaseAab()
        {
            ConfigureProjectAndScene();
            Directory.CreateDirectory("../UnityBuilds");
            BuildAndroid(
                buildAppBundle: true,
                architectures: AndroidArchitecture.ARM64,
                isDevelopment: false,
                outputPath: "../UnityBuilds/ArrowGo-unsigned-release.aab");
        }

        private static void BuildAndroid(
            bool buildAppBundle,
            AndroidArchitecture architectures,
            bool isDevelopment,
            string outputPath)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = buildAppBundle;
            PlayerSettings.Android.targetArchitectures = architectures;
            PlayerSettings.Android.useCustomKeystore = false; // No fake/debug production signing keys!

            // Invoke Google Play Services Resolver (EDM4U) silently if needed
            TryResolveAndroidDependencies();

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = isDevelopment ? BuildOptions.Development : BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            BuildSummary summary = report.summary;
            Debug.Log($"[BUILD_METRIC] Output={outputPath} Result={summary.result} SizeBytes={summary.totalSize} Errors={summary.totalErrors} Warnings={summary.totalWarnings} TimeSec={summary.totalTime.TotalSeconds:F1}");

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Android build failed for {outputPath}: {summary.result} ({summary.totalErrors} errors)");
            }
        }

        private static void TryResolveAndroidDependencies()
        {
            try
            {
                Type resolverType = Type.GetType("GooglePlayServices.PlayServicesResolver, Google.IOSResolver_v1.2.190") ??
                                    Type.GetType("GooglePlayServices.PlayServicesResolver, Google.VersionHandlerImpl_v1.2.190");
                if (resolverType == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        resolverType = asm.GetType("GooglePlayServices.PlayServicesResolver");
                        if (resolverType != null) break;
                    }
                }
                if (resolverType != null)
                {
                    var m = resolverType.GetMethod("ResolveSync", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null);
                    m?.Invoke(null, new object[] { true });
                    Debug.Log("[ArrowGoProjectBuilder] EDM4U PlayServicesResolver.ResolveSync completed.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ArrowGoProjectBuilder] EDM4U ResolveSync skipped/warning: {ex.Message}");
            }
        }

        private static void ConfigurePlayerAndBuildSettings()
        {
            PlayerSettings.companyName = "Arrow Go";
            PlayerSettings.productName = "Arrow Go";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.arrowgo.puzzle");
            PlayerSettings.bundleVersion = "1.0.1";
            PlayerSettings.Android.bundleVersionCode = 2;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Android, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            // Quality / MSAA 4x for crisp 2D arrows on Built-in pipeline
            QualitySettings.antiAliasing = 4;
            QualitySettings.vSyncCount = 0;
        }

        private static void ConfigureGoogleMobileAdsSettings()
        {
            string resDir = "Assets/GoogleMobileAds/Resources";
            Directory.CreateDirectory(resDir);
            string assetPath = Path.Combine(resDir, "GoogleMobileAdsSettings.asset");
            var existing = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (existing == null)
            {
                var t = Type.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings, GoogleMobileAds.Editor");
                if (t == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        t = asm.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings");
                        if (t != null) break;
                    }
                }
                if (t != null)
                {
                    var inst = ScriptableObject.CreateInstance(t);
                    AssetDatabase.CreateAsset(inst, assetPath);
                    existing = inst;
                }
            }

            if (existing != null)
            {
                var so = new SerializedObject(existing);
                var prop = so.FindProperty("adMobAndroidAppId");
                if (prop != null) prop.stringValue = AdConfig.TestAndroidAppId;
                var prep = so.FindProperty("enableGradleBuildPreProcessor");
                if (prep != null) prep.boolValue = true;
                var kotlinProp = so.FindProperty("enableKotlinXCoroutinesPackagingOption");
                if (kotlinProp != null) kotlinProp.boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(existing);
            }
        }

        private static void ConfigureAudioImports()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/Audio" });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (AssetImporter.GetAtPath(path) is AudioImporter imp)
                {
                    var settings = imp.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    settings.quality = 0.7f;
                    imp.defaultSampleSettings = settings;
                    imp.forceToMono = true;
                    imp.SaveAndReimport();
                }
            }
        }

        private static void ConfigureUiSpriteImports()
        {
            string[] roots =
            {
                "Assets/Resources/Icons/UI",
                "Assets/Resources/Icons/3D",
                "Assets/Resources/Emoji",
                "Assets/Resources/Sprites"
            };

            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
                foreach (string g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                    {
                        bool changed = false;
                        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
                        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; }

                        string file = Path.GetFileNameWithoutExtension(path);
                        Vector4 border = Vector4.zero;
                        if (file == "btn_blue_gradient" || file == "btn_rose_gradient") border = new Vector4(48, 0, 48, 0);
                        else if (file == "soft_shadow_pill") border = new Vector4(60, 0, 60, 0);
                        else if (file == "soft_shadow_card") border = new Vector4(46, 46, 46, 46);
                        else if (file == "rounded_border_24") border = new Vector4(30, 30, 30, 30);
                        else if (file == "pill_border") border = new Vector4(36, 0, 36, 0);
                        else if (file == "home_badge_bg_dark" || file == "home_badge_bg_lgt") border = new Vector4(32, 0, 32, 0);

                        if (ti.spriteBorder != border) { ti.spriteBorder = border; changed = true; }
                        if (changed) ti.SaveAndReimport();
                    }
                }
            }
        }

        private static void ConfigureIconImportsAndAssignment()
        {
            string fgPath = "Assets/Art/AppIcon/ic_launcher_foreground.png";
            string mainPath = "Assets/Art/AppIcon/ic_launcher.png";
            foreach (string p in new[] { fgPath, mainPath })
            {
                if (AssetImporter.GetAtPath(p) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.isReadable = true;
                    ti.mipmapEnabled = false;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    ti.SaveAndReimport();
                }
            }

            var mainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mainPath);
            if (mainTex != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { mainTex }, IconKind.Application);
            }
        }

        private static void EnsureAlwaysIncludedShaders()
        {
            var gfx = GraphicsSettings.GetGraphicsSettings();
            var so = new SerializedObject(gfx);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return;

            string[] shaderPaths =
            {
                "Assets/Resources/Shaders/ArrowVectorUnlit.shader",
                "Assets/Resources/Shaders/GridDotUnlit.shader"
            };

            foreach (string sp in shaderPaths)
            {
                Shader sh = AssetDatabase.LoadAssetAtPath<Shader>(sp);
                if (sh == null) continue;
                bool exists = false;
                for (int i = 0; i < prop.arraySize; i++)
                {
                    if (prop.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gfx);
        }

        private static void WriteCleanAndroidManifest()
        {
            Directory.CreateDirectory("Assets/Plugins/Android");
            string manifest = @"<?xml version=""1.0"" encoding=""utf-8""?>
<manifest xmlns:android=""http://schemas.android.com/apk/res/android""
          xmlns:tools=""http://schemas.android.com/tools""
          package=""com.arrowgo.puzzle""
          android:installLocation=""preferExternal"">

    <supports-screens
        android:smallScreens=""true""
        android:normalScreens=""true""
        android:largeScreens=""true""
        android:xlargeScreens=""true""
        android:anyDensity=""true"" />

    <uses-permission android:name=""android.permission.INTERNET"" />
    <uses-permission android:name=""android.permission.ACCESS_NETWORK_STATE"" />
    <uses-permission android:name=""android.permission.VIBRATE"" />
    <uses-permission android:name=""com.android.vending.BILLING"" />

    <!-- Strip unnecessary permissions that transitive SDKs might request -->
    <uses-permission android:name=""android.permission.READ_PHONE_STATE"" tools:node=""remove"" />
    <uses-permission android:name=""android.permission.WRITE_EXTERNAL_STORAGE"" tools:node=""remove"" />
    <uses-permission android:name=""android.permission.READ_EXTERNAL_STORAGE"" tools:node=""remove"" />
    <uses-permission android:name=""android.permission.ACCESS_FINE_LOCATION"" tools:node=""remove"" />
    <uses-permission android:name=""android.permission.ACCESS_COARSE_LOCATION"" tools:node=""remove"" />

    <application
        android:label=""@string/app_name""
        android:icon=""@mipmap/app_icon""
        android:allowBackup=""false""
        android:usesCleartextTraffic=""false""
        android:hardwareAccelerated=""true"">

        <!-- Unity 6.3 LTS GameActivity entry point (matches androidApplicationEntry = 2) -->
        <activity
            android:name=""com.unity3d.player.UnityPlayerGameActivity""
            android:theme=""@style/BaseUnityGameActivityTheme""
            android:screenOrientation=""portrait""
            android:launchMode=""singleTask""
            android:exported=""true""
            android:hardwareAccelerated=""true""
            android:configChanges=""mcc|mnc|locale|touchscreen|keyboard|keyboardHidden|navigation|orientation|screenLayout|uiMode|screenSize|smallestScreenSize|fontScale|layoutDirection|density"">
            <intent-filter>
                <action android:name=""android.intent.action.MAIN"" />
                <category android:name=""android.intent.category.LAUNCHER"" />
            </intent-filter>
            <meta-data android:name=""unityplayer.UnityActivity"" android:value=""true"" />
            <meta-data android:name=""android.app.lib_name"" android:value=""game"" />
        </activity>
    </application>
</manifest>
";
            File.WriteAllText(ManifestPath, manifest);
        }

        private static void CreateOrUpdateMainScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = GameConstants.Hex("#EDF1FA");
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
        }
    }
}
