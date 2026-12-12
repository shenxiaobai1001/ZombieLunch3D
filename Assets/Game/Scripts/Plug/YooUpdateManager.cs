using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using YooAsset;

namespace Game.Scripts.Main
{
    public partial class YooUpdateManager : MonoBehaviour
    {
        public static ResourcePackage package = null;
        public static ResourcePackage MainPackage = null;
        public static ResourcePackage VideoPackage = null;

        public static string mainPackageName = "DefaultPackage";
        public static string videoPackageName = "VideoPackage";
        public static string packageName = "DefaultPackage";

        /// <summary>Init 完成后先进入开始界面（Yoo 资源路径）。</summary>
        public static string StartSceneLocation = "Assets/Game/Scenes/StartScence";

        /// <summary>开始界面确认后进入的主场景（Yoo 资源路径）。</summary>
        public static string MainSceneLocation = "Assets/Game/Scenes/Main";

        /// <summary>YooAsset 运行模式</summary>
        public static EPlayMode mPlayMode = EPlayMode.OfflinePlayMode;

        public static string UpdateResUrl = "";
        public static string packageVersion = "";

        void Awake()
        {
            Debug.Log("[Yoo] YooUpdateManager 开始运行");
            DontDestroyOnLoad(gameObject);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 144;
            Game.UI.GameSettingsStore.ApplySavedVolumes();
            StartCoroutine(OnInitPackage());
        }

        IEnumerator OnInitPackage()
        {
            // 1) 主体资源包（必须成功）
            packageName = mainPackageName;
            yield return Init(packageName, required: true);
            if (MainPackage == null)
            {
                Debug.LogError("[Yoo] DefaultPackage 初始化失败，无法进入 Main");
                yield break;
            }

            YooAssets.SetDefaultPackage(MainPackage);

            // 2) 视频包（可选：Resources_video 为空或收集配置错误时跳过，避免 ErrorCode202 卡顿）
            if (HasVideoPackageAssets())
            {
                packageName = videoPackageName;
                yield return Init(packageName, required: false);
            }
            else
            {
                Debug.Log("[Yoo] Resources_video 为空，跳过 VideoPackage 初始化");
                VideoPackage = null;
            }

            // 切回默认主包，避免后续 Loaded 走错包
            YooAssets.SetDefaultPackage(MainPackage);
            package = MainPackage;
            packageName = mainPackageName;

            // InitScence → StartScence（开始界面：点开始再进 Main）
            yield return OnStartLoadStartScene();
        }

        /// <summary>初始化资源包：设置运行模式 → 请求版本 → 更新清单。</summary>
        public static IEnumerator Init(string initPackage, bool required = true)
        {
            if (!YooAssets.Initialized)
                YooAssets.Initialize();

            package = YooAssets.TryGetPackage(initPackage);
            if (package == null)
                package = YooAssets.CreatePackage(initPackage);

            Debug.Log($"[Yoo] 开始初始化资源包={package.PackageName} required={required}");
            YooAssets.SetDefaultPackage(package);

            if (Application.isEditor)
                mPlayMode = EPlayMode.EditorSimulateMode;

            bool ok = false;
            switch (mPlayMode)
            {
                case EPlayMode.EditorSimulateMode:
                    yield return YooBuildByEditorSimulateMode(required);
                    ok = package != null && package.InitializeStatus == EOperationStatus.Succeed;
                    if (ok)
                    {
                        yield return RequestPackageVersion(required);
                        yield return UpdatePackageManifest(required);
                    }
                    break;
                case EPlayMode.OfflinePlayMode:
                    yield return YooBuildByOfflinePlayMode(required);
                    ok = package != null && package.InitializeStatus == EOperationStatus.Succeed;
                    if (ok)
                    {
                        yield return RequestPackageVersion(required);
                        yield return UpdatePackageManifest(required);
                    }
                    break;
                default:
                    Debug.LogError($"[Yoo] 未支持的 PlayMode: {mPlayMode}");
                    break;
            }

            if (!ok && required)
                Debug.LogError($"[Yoo] 必需资源包初始化失败: {initPackage}");
        }

        public static IEnumerator YooBuildByEditorSimulateMode(bool required = true)
        {
            PackageInvokeBuildResult buildResult = null;
            Exception buildEx = null;
            try
            {
                buildResult = EditorSimulateModeHelper.SimulateBuild(packageName);
            }
            catch (Exception e)
            {
                buildEx = e;
            }

            if (buildEx != null || buildResult == null || string.IsNullOrEmpty(buildResult.PackageRootDirectory))
            {
                string msg = buildEx != null
                    ? buildEx.Message
                    : "SimulateBuild 返回空结果（检查 AssetBundleCollector 收集路径）";
                if (required) Debug.LogError($"[Yoo] SimulateBuild 失败 [{packageName}]: {msg}");
                else Debug.LogWarning($"[Yoo] SimulateBuild 跳过可选包 [{packageName}]: {msg}");
                yield break;
            }

            var packageRoot = buildResult.PackageRootDirectory;
            var editorFileSystemParams = FileSystemParameters.CreateDefaultEditorFileSystemParameters(packageRoot);
            var initParameters = new EditorSimulateModeParameters();
            initParameters.EditorFileSystemParameters = editorFileSystemParams;
            var initOperation = package.InitializeAsync(initParameters);
            yield return initOperation;

            if (initOperation.Status == EOperationStatus.Succeed)
                Debug.Log($"[Yoo] 资源包初始化成功：{packageName}");
            else if (required)
                Debug.LogError($"[Yoo] 资源包初始化失败：{initOperation.Error}");
            else
                Debug.LogWarning($"[Yoo] 可选资源包初始化失败：{initOperation.Error}");
        }

        public static IEnumerator YooBuildByOfflinePlayMode(bool required = true)
        {
            var buildinFileSystemParams = FileSystemParameters.CreateDefaultBuildinFileSystemParameters();
            var initParameters = new OfflinePlayModeParameters();
            initParameters.BuildinFileSystemParameters = buildinFileSystemParams;
            var initOperation = package.InitializeAsync(initParameters);
            yield return initOperation;

            if (initOperation.Status == EOperationStatus.Succeed)
                Debug.Log($"[Yoo] 资源包初始化成功：{packageName}");
            else if (required)
                Debug.LogError($"[Yoo] 资源包初始化失败：{initOperation.Error}");
            else
                Debug.LogWarning($"[Yoo] 可选资源包初始化失败：{initOperation.Error}");
        }

        public static IEnumerator RequestPackageVersion(bool required = true)
        {
            var pkg = YooAssets.GetPackage(packageName);
            if (pkg == null || pkg.InitializeStatus != EOperationStatus.Succeed)
            {
                if (required) Debug.LogError($"[Yoo] RequestPackageVersion 跳过：包未就绪 {packageName}");
                yield break;
            }

            var operation = pkg.RequestPackageVersionAsync();
            yield return operation;

            if (operation.Status == EOperationStatus.Succeed)
            {
                packageVersion = operation.PackageVersion;
                Debug.Log($"[Yoo] Request package Version : {packageVersion}");
            }
            else if (required)
                Debug.LogError(operation.Error);
            else
                Debug.LogWarning(operation.Error);
        }

        public static IEnumerator UpdatePackageManifest(bool required = true)
        {
            var pkg = YooAssets.GetPackage(packageName);
            if (pkg == null || pkg.InitializeStatus != EOperationStatus.Succeed)
            {
                if (required) Debug.LogError($"[Yoo] UpdatePackageManifest 跳过：包未就绪 {packageName}");
                yield break;
            }

            var operation = pkg.UpdatePackageManifestAsync(packageVersion);
            yield return operation;

            if (operation.Status == EOperationStatus.Succeed)
            {
                switch (packageName)
                {
                    case "DefaultPackage":
                        MainPackage = pkg;
                        break;
                    case "VideoPackage":
                        VideoPackage = pkg;
                        break;
                }
                Debug.Log($"[Yoo] Manifest 更新成功：{packageName}");
            }
            else if (required)
                Debug.LogError(operation.Error);
            else
                Debug.LogWarning(operation.Error);
        }

        /// <summary>Init 完成 → 进入 StartScence。</summary>
        public static IEnumerator OnStartLoadStartScene()
        {
            Debug.Log($"[Yoo] 开始加载场景 StartScence，MainPackage={MainPackage}");
            if (MainPackage == null)
            {
                Debug.LogError("[Yoo] MainPackage 为空，无法加载 StartScence");
                yield break;
            }

            var handle = MainPackage.LoadSceneAsync(
                StartSceneLocation,
                LoadSceneMode.Single,
                LocalPhysicsMode.None,
                false);
            yield return handle;

            if (handle.Status != EOperationStatus.Succeed)
            {
                Debug.LogError($"[Yoo] 加载 StartScence 失败: {handle.LastError}\nlocation={StartSceneLocation}，回退直接进 Main");
                yield return OnStartLoadMainScene();
            }
            else
                Debug.Log("[Yoo] StartScence 加载完成");
        }

        /// <summary>Start → 进入 Main。</summary>
        public static IEnumerator OnStartLoadMainScene()
        {
            Debug.Log($"[Yoo] 开始加载场景 Main，MainPackage={MainPackage}");
            if (MainPackage == null)
            {
                Debug.LogError("[Yoo] MainPackage 为空，无法加载 Main");
                yield break;
            }

            var handle = MainPackage.LoadSceneAsync(
                MainSceneLocation,
                LoadSceneMode.Single,
                LocalPhysicsMode.None,
                false);
            yield return handle;

            if (handle.Status != EOperationStatus.Succeed)
                Debug.LogError($"[Yoo] 加载 Main 失败: {handle.LastError}\nlocation={MainSceneLocation}");
            else
                Debug.Log("[Yoo] Main 场景加载完成");
        }

        /// <summary>兼容旧调用名：现指向 Start。</summary>
        public static IEnumerator OnStartLoadInitScene() => OnStartLoadStartScene();

        /// <summary>视频包目录是否有可收集资源；空目录 SimulateBuild 会抛 ErrorCode202。</summary>
        static bool HasVideoPackageAssets()
        {
            const string videoRoot = "Assets/Game/Resources_video";
#if UNITY_EDITOR
            if (!UnityEditor.AssetDatabase.IsValidFolder(videoRoot))
                return false;
            var guids = UnityEditor.AssetDatabase.FindAssets("", new[] { videoRoot });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || UnityEditor.AssetDatabase.IsValidFolder(path))
                    continue;
                return true;
            }
            return false;
#else
            // 真机：有 VideoPackage 构建产物再由 Init 决定成败
            return true;
#endif
        }
    }

    /// <summary>远端资源地址查询服务类</summary>
    public class RemoteServices : IRemoteServices
    {
        private readonly string _defaultHostServer;
        private readonly string _fallbackHostServer;

        public RemoteServices(string defaultHostServer, string fallbackHostServer)
        {
            _defaultHostServer = defaultHostServer;
            _fallbackHostServer = fallbackHostServer;
        }

        string IRemoteServices.GetRemoteMainURL(string fileName)
        {
            return $"{_defaultHostServer}/{fileName}";
        }

        string IRemoteServices.GetRemoteFallbackURL(string fileName)
        {
            return $"{_fallbackHostServer}/{fileName}";
        }
    }
}
