using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

namespace SimGT.Editor
{
    public static class ClubBuild
    {
        public const string ScenePath="Assets/Scenes/Club.unity";
        [MenuItem("SimGT/Prepare project")]
        public static void Prepare(){
            var glazing=new FileInfo("Assets/Resources/Radiance/Glass.bytes");
            if(!glazing.Exists||glazing.Length!=Model.All.Length*96L)
                throw new BuildFailedException("Re-export the complete windscreen table before building.");
            if(!File.Exists(ScenePath)){
                var active=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var root=new GameObject("SimGT | Driving Club");
                root.AddComponent<ClubGame>();
                if(!EditorSceneManager.SaveScene(active,ScenePath))throw new InvalidOperationException("Scene could not be saved");
            }
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            PlayerSettings.companyName="Meridian Works";
            PlayerSettings.productName="SimGT";
            PlayerSettings.bundleVersion=ClubGame.Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"com.meridianworks.simgt");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            PlayerSettings.colorSpace=ColorSpace.Linear;
            PlayerSettings.enableFrameTimingStats=true;
            PlayerSettings.allowHDRDisplaySupport=true;
            // macOS only advertises HDR and runtime SDR switching after
            // initialising the display path. The pilot can opt out in-game.
            PlayerSettings.useHDRDisplay=true;
            PlayerSettings.runInBackground=true;
            PlayerSettings.resizableWindow=true;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth=1920;
            PlayerSettings.defaultScreenHeight=1080;
            PlayerSettings.SplashScreen.show=false;
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/SimGT.png");
            if(icon){
                int n=PlayerSettings.GetIconSizes(NamedBuildTarget.Unknown,IconKind.Application).Length;
                Texture2D[] list=new Texture2D[n];
                for(int i=0;i<n;i++)list[i]=icon;
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown,list,IconKind.Application);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("CLUB_PROJECT_READY");
        }
        [MenuItem("SimGT/Build macOS player")]
        public static void Player(){
            string path=Environment.GetEnvironmentVariable("SIMGT_BUILD")??$"Builds/SimGT-{ClubGame.Version}.app";
            if(string.Equals(Path.GetFullPath(path),Path.GetFullPath("Builds/SimGT.app"),StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("The installed stable player is protected. Use a separate SIMGT_BUILD path.");
            Build(BuildTarget.StandaloneOSX,path,BuildOptions.CompressWithLz4);
            ConfigureTransport(Path.GetFullPath(path));
        }
        [MenuItem("SimGT/Build Windows x64 player")]
        public static void Windows(){
            string path=Environment.GetEnvironmentVariable("SIMGT_BUILD")??"Builds/Windows/SimGT.exe";
            if(!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("SIMGT_BUILD must name a Windows .exe file.");
            // The shader fallback runs on D3D11 without the macOS Metal plug-in.
            Build(BuildTarget.StandaloneWindows64,path,BuildOptions.None);
        }
        static void Build(BuildTarget target,string path,BuildOptions compression){
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
                throw new BuildFailedException("Missing Unity build support for "+target);
            Prepare();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var options=new BuildPlayerOptions{
                scenes=new[]{ScenePath},locationPathName=path,target=target,
                options=compression
            };
            BuildReport result=BuildPipeline.BuildPlayer(options);
            Debug.Log($"PLAYER {result.summary.result} {result.summary.totalSize/1048576} MiB {result.summary.totalTime.TotalSeconds:F1} s");
            if(result.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("See build log");
        }
        // The local standalone player is ad-hoc signed. Include Apple's
        // consent text in that signature, without a shell or wildcard grants.
        static void ConfigureTransport(string app){
            string plist=Path.Combine(app,"Contents","Info.plist");
            void Tool(string exe,string arguments){
                var info=new System.Diagnostics.ProcessStartInfo(exe,arguments){UseShellExecute=false};
                using var job=System.Diagnostics.Process.Start(info);
                job.WaitForExit();
                if(job.ExitCode!=0)throw new BuildFailedException(exe+" failed for "+app);
            }
            Tool("/usr/bin/plutil","-replace NSAppleEventsUsageDescription -string \"连接 Apple Music 后，SimGT 会显示当前曲目与封面，并按你的操作控制播放、切歌或调整音乐 App 音量。\" \""+plist+"\"");
            Tool("/usr/bin/codesign","--force --sign - --preserve-metadata=identifier,entitlements,flags \""+app+"\"");
        }
    }
}
