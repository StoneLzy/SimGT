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
                var sceneGame=new SerializedObject(root.AddComponent<ClubGame>());
                sceneGame.FindProperty("soundtrackCover").objectReferenceValue=
                    AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/SimGT.png");
                sceneGame.ApplyModifiedPropertiesWithoutUndo();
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
        // This player can be kept beside the last release while evaluating
        // save format changes. Never promote the symbol to PlayerSettings.
        [MenuItem("SimGT/Build offline preview/macOS")]
        public static void Preview(){
            string path=Environment.GetEnvironmentVariable("SIMGT_PREVIEW_BUILD")??"Builds/SimGT-Offline-Preview.app";
            if(!Path.GetFileName(path).Equals("SimGT-Offline-Preview.app",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("The offline preview must have its own SimGT-Offline-Preview.app path.");
            Build(BuildTarget.StandaloneOSX,path,BuildOptions.CompressWithLz4,preview:true);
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
        // Keep the symbol local to this player. A subsequent offline build
        // must not inherit the networking code, identity or product directory.
        [MenuItem("SimGT/Build Online/macOS")]
        public static void Online()=>OnlinePlayer(BuildTarget.StandaloneOSX);
        [MenuItem("SimGT/Build Online/Windows x64")]
        public static void OnlineWindows()=>OnlinePlayer(BuildTarget.StandaloneWindows64);
        [MenuItem("SimGT/Build Combined/macOS")]
        public static void Combined()=>OnlinePlayer(BuildTarget.StandaloneOSX,true);
        [MenuItem("SimGT/Build Combined/Windows x64")]
        public static void CombinedWindows()=>OnlinePlayer(BuildTarget.StandaloneWindows64,true);
        static void OnlinePlayer(BuildTarget target,bool combined=false){
            bool mac=target==BuildTarget.StandaloneOSX;
            string output=combined?(mac?"Builds/Beta/SimGT-Combined.app":"Builds/Beta/Combined/SimGT-Combined.exe"):
                Environment.GetEnvironmentVariable("SIMGT_ONLINE_BUILD")??
                (mac?$"Builds/SimGT-Online-{ClubGame.OnlineVersion}.app":$"Builds/Online-{ClubGame.OnlineVersion}/SimGT-Online.exe");
            string file=Path.GetFileName(output);
            if(!combined&&!file.StartsWith("SimGT-Online-",StringComparison.OrdinalIgnoreCase)&&
                !file.Equals("SimGT-Online.exe",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Use a separate SimGT-Online-<version>.app or SimGT-Online.exe path.");
            if(!file.EndsWith(mac?".app":".exe",StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Wrong platform for the online player.");
            // The ID is public, unlike a service key. Include it only in the
            // requested online build, never in the solo data or project assets.
            string project=Environment.GetEnvironmentVariable("SIMGT_RELAY_PROJECT")?.Trim();
            if(!string.IsNullOrEmpty(project)&&(!Guid.TryParseExact(project,"D",out var id)||id==Guid.Empty))
                throw new BuildFailedException("SIMGT_RELAY_PROJECT must be a Unity Cloud Project ID.");
            Build(target,output,mac?BuildOptions.CompressWithLz4:BuildOptions.None,true,combined:combined);
            string data=mac?Path.Combine(output,"Contents","Resources","Data"):
                Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)),Path.GetFileNameWithoutExtension(output)+"_Data");
            string config=Path.Combine(data,"StreamingAssets","SimGT-Project.txt");
            if(!string.IsNullOrEmpty(project))File.WriteAllText(config,project);
            else if(File.Exists(config))File.Delete(config);
            if(mac)ConfigureTransport(Path.GetFullPath(output),true,combined);
        }
        static void Build(BuildTarget target,string path,BuildOptions compression,bool online=false,bool preview=false,bool combined=false){
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
                throw new BuildFailedException("Missing Unity build support for "+target);
            Prepare();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var options=new BuildPlayerOptions{
                scenes=new[]{ScenePath},locationPathName=path,target=target,
                options=compression
            };
            BuildReport result;
            if(combined||online){
                bool localPreview=combined&&Environment.GetEnvironmentVariable("SIMGT_EVOLUTION_PREVIEW")=="1";
                options.extraScriptingDefines=localPreview?new[]{"SIMGT_ONLINE","SIMGT_COMBINED","SIMGT_PREVIEW"}:
                    combined?new[]{"SIMGT_ONLINE","SIMGT_COMBINED"}:new[]{"SIMGT_ONLINE"};
                try{
                    // Keep the combined player's data root for importing the solo
                    // profile, but give it its own identity alongside both releases.
                    if(combined)PlayerSettings.bundleVersion=ClubGame.CombinedVersion;
                    else{
                        PlayerSettings.productName="SimGT Online";
                        PlayerSettings.bundleVersion=ClubGame.OnlineVersion;
                    }
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,
                        combined?"com.meridianworks.simgt.combined":"com.meridianworks.simgt.online");
                    result=BuildPipeline.BuildPlayer(options);
                }finally{
                    PlayerSettings.productName="SimGT";
                    PlayerSettings.bundleVersion=ClubGame.Version;
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"com.meridianworks.simgt");
                    AssetDatabase.SaveAssets();
                }
            }else{
                if(preview)options.extraScriptingDefines=new[]{"SIMGT_PREVIEW"};
                result=BuildPipeline.BuildPlayer(options);
            }
            Debug.Log($"PLAYER {result.summary.result} {result.summary.totalSize/1048576} MiB {result.summary.totalTime.TotalSeconds:F1} s");
            if(result.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("See build log");
        }
        // The local standalone player is ad-hoc signed. Include Apple's
        // consent text in that signature, without a shell or wildcard grants.
        static void ConfigureTransport(string app,bool online=false,bool combined=false){
            string plist=Path.Combine(app,"Contents","Info.plist");
            void Tool(string exe,string arguments){
                var info=new System.Diagnostics.ProcessStartInfo(exe,arguments){UseShellExecute=false};
                using var job=System.Diagnostics.Process.Start(info);
                job.WaitForExit();
                if(job.ExitCode!=0)throw new BuildFailedException(exe+" failed for "+app);
            }
            Tool("/usr/bin/plutil","-replace NSAppleEventsUsageDescription -string \"连接 Apple Music 后，SimGT 会显示当前曲目与封面，并按你的操作控制播放、切歌或调整音乐 App 音量。\" \""+plist+"\"");
            if(online)Tool("/usr/bin/plutil","-replace CFBundleVersion -string "+(combined?"430":"1")+" \""+plist+"\"");
            if(online)Tool("/usr/bin/plutil","-replace NSLocalNetworkUsageDescription -string \"与同一网络中的车手创建或加入最多四人的比赛。\" \""+plist+"\"");
            Tool("/usr/bin/codesign","--force --sign - --preserve-metadata=identifier,entitlements,flags \""+app+"\"");
        }
    }
}
