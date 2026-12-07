using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using XanaduYonder.Runtime;
using XanaduYonder.Runtime.BakeryBasket;

namespace XanaduYonder.EditorTools
{
    public static class ProjectBuild
    {
        public const string ScenePath = "Assets/Scenes/Bootstrap.unity";
        public const string PackageName = "com.duanyao.xanaduyonder";
        public const string Version = "1.1.0";
        public const int VersionCode = 19;

        [MenuItem("XanaduYonder/Prepare project")]
        public static void PrepareProject()
        {
            RunOrFail(Prepare);
        }

        [MenuItem("XanaduYonder/Build Android APK")]
        public static void BuildAndroid()
        {
            BuildAndroidDeviceDebug();
        }

        public static void BuildAndroidDeviceDebug()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                var customKeystore = PlayerSettings.Android.useCustomKeystore;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".debug");
                    PlayerSettings.productName = "XanaduYonder Debug";
                    PlayerSettings.Android.useCustomKeystore = false;
                    BuildApk("-debug.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    PlayerSettings.Android.useCustomKeystore = customKeystore;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        // Isolated device validation never replaces a release or another worktree's APK.
        public static void BuildAndroidIdiomValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".idiomtest");
                    PlayerSettings.productName = "Xanadu 成语测试";
                    BuildApk("-idiom-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidSnakeValidation()
        {
            RunOrFail(() =>
            {
                var applicationId=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName=PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,PackageName+".snaketest");
                    PlayerSettings.productName="Xanadu 贪吃蛇测试";
                    BuildApk("-snake-validation.apk",BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,applicationId);
                    PlayerSettings.productName=productName;AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidSheepValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".sheeptest");
                    PlayerSettings.productName = "Xanadu 旸测试";
                    BuildApk("-sheep-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidDinoValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".dinotest");
                    PlayerSettings.productName = "Xanadu Dino测试";
                    BuildApk("-dino-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidWatermelonValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".watermelontest");
                    PlayerSettings.productName = "Xanadu 西瓜测试";
                    BuildApk("-watermelon-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidMinesweeperValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".minesweepertest");
                    PlayerSettings.productName = "Xanadu 扫雷测试";
                    BuildApk("-minesweeper-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidSokobanValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".sokobantest");
                    PlayerSettings.productName = "Xanadu 推箱子测试";
                    BuildApk("-sokoban-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidSlidingPuzzleValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".slidingpuzzletest");
                    PlayerSettings.productName = "Xanadu 华容道测试";
                    BuildApk("-sliding-puzzle-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidFlappyBirdValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".flappybirdtest");
                    PlayerSettings.productName = "Xanadu 飞行测试";
                    FlappyAssetPreparation.Ensure();
                    BuildApk("-flappy-bird-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidLinkMatchValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".linkmatchtest");
                    PlayerSettings.productName = "Xanadu 连连看测试";
                    BuildApk("-link-match-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }


        // User preview stays side-by-side with the installed app, without the Development runtime.
        // All Android build entries omit the Development runtime; debug signing remains independent.
        public static void BuildZumaPreview()
        {
            RunOrFail(() =>
            {
                var identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var product = PlayerSettings.productName;
                var development = EditorUserBuildSettings.development;
                var allowDebugging = EditorUserBuildSettings.allowDebugging;
                var connectProfiler = EditorUserBuildSettings.connectProfiler;
                var buildAppBundle = EditorUserBuildSettings.buildAppBundle;
                var exportGradleProject = EditorUserBuildSettings.exportAsGoogleAndroidProject;
                var customKeystore = PlayerSettings.Android.useCustomKeystore;
                try
                {
                    Prepare();
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.allowDebugging = false;
                    EditorUserBuildSettings.connectProfiler = false;
                    // A non-Development build can still use the local debug signing identity.
                    PlayerSettings.Android.useCustomKeystore = false;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".zumapreview");
                    PlayerSettings.productName = "Xanadu Zuma Preview";
                    BuildApk("-zuma-preview.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, identifier);
                    PlayerSettings.productName = product;
                    EditorUserBuildSettings.development = development;
                    EditorUserBuildSettings.allowDebugging = allowDebugging;
                    EditorUserBuildSettings.connectProfiler = connectProfiler;
                    EditorUserBuildSettings.buildAppBundle = buildAppBundle;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject = exportGradleProject;
                    PlayerSettings.Android.useCustomKeystore = customKeystore;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidGomokuValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".gomokutest");
                    PlayerSettings.productName = "Xanadu 五子棋测试";
                    BuildApk("-gomoku-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidClassicBoardGamesValidation()
        {
            RunOrFail(() =>
            {
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".classicboardgamestest");
                    PlayerSettings.productName = "Xanadu 棋类测试";
                    BuildApk("-classic-board-games-validation.apk", BuildOptions.StrictMode);
                }
            });
        }

        public static void BuildAndroidTetrisValidation()
        {
            RunOrFail(() =>
            {
                // This existing scope snapshots shared Unity settings, independently of game assets.
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".tetristest");
                    PlayerSettings.productName = "Xanadu 方块测试";
                    BuildApk("-tetris-validation.apk", BuildOptions.StrictMode);
                }
            });
        }

        public static void BuildAndroidGoldMinerValidation()
        {
            RunOrFail(() =>
            {
                // Capture before Prepare, including its branding, graphics, quality and editor changes.
                // Dispose runs before RunOrFail can exit the batch process on a failed build.
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    GoldMinerAssetImporter.Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".goldminertest");
                    PlayerSettings.productName = "Xanadu 矿工测试";
                    BuildApk("-gold-miner-validation.apk", BuildOptions.StrictMode);
                }
            });
        }


        public static void BuildAircraftFirePreview()
        {
            RunOrFail(() =>
            {
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    // An offline, locally signed validation app, without the Development
                    // Player's profiler/debug-network permissions or release signing.
                    EditorUserBuildSettings.development = false;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".aircrafttest");
                    PlayerSettings.productName = "Xanadu 飞机大战";
                    PlayerSettings.bundleVersion = Version;
                    PlayerSettings.Android.bundleVersionCode = VersionCode;
                    BuildApk("-aircraft-fire-preview.apk", BuildOptions.StrictMode, version: Version);
                }
            });
        }



        public static void BuildLevelDevilPreview()
        {
            RunOrFail(() =>
            {
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    // A separate package preserves the installed collection and saves.
                    // Non-Development avoids Unity's diagnostic network permissions.
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.allowDebugging = false;
                    EditorUserBuildSettings.connectProfiler = false;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".leveldeviltest");
                    PlayerSettings.productName = "Xanadu 只有一道门";
                    BuildApk("-level-devil-preview.apk", BuildOptions.StrictMode);
                }
            });
        }

        public static void BuildCutTheRopeTest()
        {
            RunOrFail(() =>
            {
                // Dispose restores Prepare's serialized settings and Editor flags in finally,
                // including failed builds, before RunOrFail can terminate the Editor process.
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.allowDebugging = false;
                    EditorUserBuildSettings.connectProfiler = false;
                    EditorUserBuildSettings.buildAppBundle = false;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                    PlayerSettings.Android.useCustomKeystore = false;
                    PlayerSettings.Android.forceInternetPermission = false;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".cuttheropetest");
                    PlayerSettings.productName = "割绳子测试";
                    BuildApk("-cut-the-rope-test.apk", BuildOptions.StrictMode);
                }
            });
        }

        public static void BuildZhaoyunAdouPreview()
        {
            RunOrFail(() =>
            {
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.allowDebugging = false;
                    EditorUserBuildSettings.connectProfiler = false;
                    EditorUserBuildSettings.buildAppBundle = false;
                    EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                    PlayerSettings.Android.useCustomKeystore = false;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".zhaoyunadoupreview");
                    PlayerSettings.productName = "Xanadu 赵云与阿斗";
                    BuildApk("-zhaoyun-adou-preview.apk", BuildOptions.StrictMode);
                }
            });
        }

        public static void BuildAndroidStartupValidation()
        {
            RunOrFail(() =>
            {
                using (new GoldMinerBuildSettingsScope())
                {
                    Prepare();
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.allowDebugging = false;
                    EditorUserBuildSettings.connectProfiler = false;
                    PlayerSettings.Android.useCustomKeystore = false;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".startuptest");
                    PlayerSettings.productName = "Xanadu 启动测试";
                    BuildApk("-startup-validation.apk", BuildOptions.StrictMode);
                }
            });
        }

        // Called by scripts/build.sh android --configuration release. This intermediate is not a distributable release:
        // the script replaces its debug signature with the private release identity.
        public static void BuildAndroidRelease()
        {
            RunOrFail(() =>
            {
                var development = EditorUserBuildSettings.development;
                var allowDebugging = EditorUserBuildSettings.allowDebugging;
                var connectProfiler = EditorUserBuildSettings.connectProfiler;
                var customKeystore = PlayerSettings.Android.useCustomKeystore;
                try
                {
                    Prepare();
                    EditorUserBuildSettings.development = false;
                    EditorUserBuildSettings.allowDebugging = false;
                    EditorUserBuildSettings.connectProfiler = false;
                    // Private signing credentials never enter Unity or ProjectSettings.
                    PlayerSettings.Android.useCustomKeystore = false;
                    BuildApk("-release-intermediate.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    EditorUserBuildSettings.development = development;
                    EditorUserBuildSettings.allowDebugging = allowDebugging;
                    EditorUserBuildSettings.connectProfiler = connectProfiler;
                    PlayerSettings.Android.useCustomKeystore = customKeystore;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidHappyBallValidation()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".happyballtest");
                    PlayerSettings.productName = "Xanadu 球球测试";
                    BuildApk("-happy-ball-validation.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        public static void BuildAndroidBakeryBasketPrototype()
        {
            RunOrFail(() =>
            {
                var applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var productName = PlayerSettings.productName;
                var bundleVersion = PlayerSettings.bundleVersion;
                var versionCode = PlayerSettings.Android.bundleVersionCode;
                var customKeystore = PlayerSettings.Android.useCustomKeystore;
                try
                {
                    Prepare();
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName + ".bakerytest");
                    PlayerSettings.productName = "Xanadu " + BakeryPage.DisplayName + "原型";
                    PlayerSettings.bundleVersion = Version + "-bakery.11";
                    PlayerSettings.Android.bundleVersionCode = VersionCode + 10;
                    PlayerSettings.Android.useCustomKeystore = false;
                    BuildApk("-bakery-basket-prototype-v11.apk", BuildOptions.StrictMode);
                }
                finally
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
                    PlayerSettings.productName = productName;
                    PlayerSettings.bundleVersion = bundleVersion;
                    PlayerSettings.Android.bundleVersionCode = versionCode;
                    PlayerSettings.Android.useCustomKeystore = customKeystore;
                    AssetDatabase.SaveAssets();
                }
            });
        }

        private static void BuildApk(string suffix, BuildOptions options, Action<BuildReport> completed = null, string version = null)
        {
            RemovedGamesBuildGuard.VerifySource();
            const BuildOptions developmentOptions = BuildOptions.Development | BuildOptions.AllowDebugging |
                BuildOptions.ConnectWithProfiler | BuildOptions.EnableDeepProfilingSupport;
            var requestedDevelopmentOptions = options & developmentOptions;
            if (requestedDevelopmentOptions != BuildOptions.None || EditorUserBuildSettings.development ||
                EditorUserBuildSettings.allowDebugging || EditorUserBuildSettings.connectProfiler)
                throw new InvalidOperationException("Android APKs must exclude the Unity Development runtime. " +
                    "Debug signing does not enable Development, script debugging or profiling. " +
                    "Rejected BuildOptions=" + requestedDevelopmentOptions +
                    ", development=" + EditorUserBuildSettings.development +
                    ", allowDebugging=" + EditorUserBuildSettings.allowDebugging +
                    ", connectProfiler=" + EditorUserBuildSettings.connectProfiler + ".");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Install this Editor's Android Build Support, SDK/NDK and OpenJDK modules.");
            RunMojiangPackaging("");
            AssetDatabase.ImportAsset("Assets/Plugins/Android/MojiangContent.aar", ImportAssetOptions.ForceSynchronousImport);
            var output = Path.GetFullPath("artifacts/builds/XanaduYonder-" + (version ?? Version) + suffix);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            // DetailedBuildReport omits packedAssets when Unity reuses Android player data.
            // Invalidate only its generated freshness marker so each APK has its own asset inventory.
            var playerDataMarker = Path.Combine("Library", "PlayerDataCache", "Android", "DataBuildDirtyInfo.json");
            if (File.Exists(playerDataMarker)) File.Delete(playerDataMarker);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = options | BuildOptions.DetailedBuildReport
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Android build {report.summary.result}: {report.summary.totalErrors} errors.");
            if (!File.Exists(output))
                throw new IOException("Unity reported success but the APK does not exist: " + output);
            RemovedGamesBuildGuard.WritePackedAssets(report, output + ".packed-assets.txt");
            VerifyAndroidRuntime(output);
            RunMojiangPackaging(" --verify-apk " + QuoteBuildArgument(output));
            Debug.Log($"Android APK: {output} ({new FileInfo(output).Length} bytes)");
            completed?.Invoke(report);
        }

        private static void RunMojiangPackaging(string arguments)
        {
            var start = new System.Diagnostics.ProcessStartInfo("python3",
                QuoteBuildArgument(Path.GetFullPath("scripts/mojiang/build-content.py")) + arguments)
            {
                WorkingDirectory = Path.GetFullPath("."),
                UseShellExecute = false,
                RedirectStandardError = true
            };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                if (process == null) throw new BuildFailedException("Could not prepare offline Mojiang content.");
                var errors = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new BuildFailedException("Mojiang content verification failed: " + errors);
            }
        }

        private static void VerifyAndroidRuntime(string apk)
        {
#if UNITY_ANDROID
            var sdk = UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath;
            if (string.IsNullOrEmpty(sdk))
                sdk = Path.Combine(BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None), "SDK");
            var aapt = Path.Combine(sdk, "build-tools/36.0.0/aapt");
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "python3",
                Arguments = QuoteBuildArgument(Path.GetFullPath("scripts/verify-android-runtime.py")) + " " +
                    QuoteBuildArgument(apk) + " --aapt " + QuoteBuildArgument(aapt) +
                    " --expected-package " + QuoteBuildArgument(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)),
                WorkingDirectory = Path.GetFullPath("."),
                UseShellExecute = false,
                RedirectStandardError = true
            };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                if (process == null) throw new BuildFailedException("Could not verify the Android runtime.");
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new BuildFailedException("Android runtime verification failed: " + error);
            }
#else
            throw new BuildFailedException("Android runtime verification requires the Android build target.");
#endif
        }

        private static string QuoteBuildArgument(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        public static void ValidatePersistence()
        {
            PersistenceChecks.Run();
        }

        [MenuItem("XanaduYonder/Configure VS Code")]
        public static void ConfigureCodeEditor()
        {
            RunOrFail(() =>
            {
                var editor = Environment.GetEnvironmentVariable("UNITY_SCRIPT_EDITOR");
                if (string.IsNullOrEmpty(editor)) editor = "/Applications/Visual Studio Code.app";
                if (!Directory.Exists(editor) && !File.Exists(editor))
                    throw new FileNotFoundException("Set UNITY_SCRIPT_EDITOR to the installed code editor.", editor);
                Unity.CodeEditor.CodeEditor.SetExternalScriptEditor(editor);
                Unity.CodeEditor.CodeEditor.CurrentEditor.SyncAll();
                Debug.Log("Configured external C# editor: " + editor);
            });
        }

        private static void Prepare()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            PlayerSettings.companyName = "DuanYao";
            PlayerSettings.productName = "XanaduYonder";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = false;
            PlayerSettings.defaultScreenWidth = 480;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            // Startup remains portrait; the Zuma page requests fixed landscape only while active.
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.Android.optimizedFramePacing = true;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 0;
            QualitySettings.shadows = ShadowQuality.Disable;
            AppBranding.Configure();
            SetLegacyInput();
            EnsureBootstrapScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Prepared portrait Android ARM64 IL2CPP project: " + PackageName + " " + Version);
        }

        internal static void SetLegacyInput()
        {
            // Unity exposes this setting through serialized PlayerSettings rather than a public setter.
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets.Length == 0)
                throw new InvalidOperationException("Unity PlayerSettings asset was not created.");
            using (var settings = new SerializedObject(assets[0]))
            {
                var input = settings.FindProperty("activeInputHandler");
                if (input == null)
                    throw new InvalidOperationException("Pinned Unity Editor lacks the activeInputHandler setting.");
                input.intValue = 0; // Input Manager (Old).
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static void EnsureBootstrapScene()
        {
            if (File.Exists(ScenePath))
            {
                var existing = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                foreach (var root in existing.GetRootGameObjects())
                {
                    var app = root.GetComponentInChildren<AppController>(true);
                    if (app != null)
                    {
                        ConfigureLaunchArtwork(app);
                        if (!EditorSceneManager.SaveScene(existing, ScenePath))
                            throw new IOException("Failed to save bootstrap launch artwork: " + ScenePath);
                        return;
                    }
                }
                throw new InvalidOperationException(ScenePath + " is missing AppController. Restore the bootstrap scene before building.");
            }

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Background Camera", typeof(Camera), typeof(AudioListener));
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(247, 244, 236, 255);
            camera.orthographic = true;
            camera.cullingMask = 0;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            cameraObject.transform.position = new Vector3(0, 0, -10);
            var controller = new GameObject("XanaduYonder App", typeof(AppController)).GetComponent<AppController>();
            ConfigureLaunchArtwork(controller);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Failed to save bootstrap scene: " + ScenePath);
        }

        private static void ConfigureLaunchArtwork(AppController app)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/XY_logo.png");
            if (texture == null || texture.width != texture.height)
                throw new InvalidOperationException("The complete square launch artwork is missing.");
            var splash = app.GetComponent<BrandSplash>();
            if (splash == null) splash = app.gameObject.AddComponent<BrandSplash>();
            splash.Logo = texture;
            EditorUtility.SetDirty(splash);
        }

        private static void RunOrFail(Action action)
        {
            try { action(); }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                else
                    throw;
            }
        }
    }
}
