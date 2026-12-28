using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SimGT
{
    // The transport owns a child AudioSource. The engine's procedural
    // OnAudioFilterRead must never overwrite a music buffer.
    public sealed class ClubMusic:IDisposable
    {
        public enum Mode { Closed,Consent,Denied,Idle,Paused,Playing,Busy,Unavailable }
        public const int Poll=0,Connect=1,Previous=2,Toggle=3,Next=4,Pause=5;
        // Keep separate bookmarks for each collection. New sessions open
        // with the title theme, short races advance the driving playlist.
        const int RoadFirst=4;
        static readonly string[] paths={
            "Score400/Theme","Audio/HarbourRun","Score400/Menu2","Score400/Menu3",
            "Score400/Drive4","Score400/Drive1","Score400/Drive5",
            "Score400/Drive2","Score400/Drive6","Score400/Drive3"};
        static readonly string[] songs={
            "港湾晨光  /  Harbour Hours","Harbour Run",
            "潮汐信笺  /  Tidal Letters","松影露台  /  Pine Terrace",
            "山路晴风  /  Open Switchbacks","蓝天快线  /  Skyline Local",
            "灯海航线  /  Lantern Ferry","零点环线  /  Midnight Loop",
            "森林快车  /  Forest Express","交错节拍  /  Crosswind"};
        readonly bool[] unavailable=new bool[paths.Length];
        ResourceRequest loading;
        AudioClip standby;
        int wanted,current=-1,preparing=-1,menuSong,lastRoad=RoadFirst-1;
        bool road,restart,wasPlaying;

        int Step(int from,int direction){
            int first=road?RoadFirst:0,count=road?paths.Length-RoadFirst:RoadFirst;
            for(int i=0;i<count;i++){
                from=from<first||from>=first+count?
                    direction>0?first:first+count-1:first+(from-first+count+direction)%count;
                if(!unavailable[from])return from;
            }
            // An older resource pack may only have Harbour Run.
            for(int i=0;i<RoadFirst;i++)if(!unavailable[i])return i;
            return -1;
        }
        void Select(int index){
            wanted=index;
            if(road&&wanted>=RoadFirst)lastRoad=wanted;
            restart=current==wanted&&current>=0;
            AnnouncedAt=-30;
        }
        internal void RestartSong(){
            if(!External&&wanted>=0)Select(wanted);
        }
        void Playlist(bool driving){
            if(driving==road)return;
            road=driving;
            if(road){
                menuSong=wanted;
                Select(Step(lastRoad,1));
            }else Select(menuSong>=0&&!unavailable[menuSong]?menuSong:Step(-1,1));
        }
        void ReleaseStandby(){
            if(standby&&standby!=clip)Resources.UnloadAsset(standby);
            standby=null;preparing=-1;
        }
        void Prepare(int index){
            // At most one compressed clip is queued. During a burst of skips
            // drain the outstanding request before asking for the final choice.
            if(loading!=null){
                if(!loading.isDone)return;
                standby=loading.asset as AudioClip;loading=null;
                if(!standby){Missing();return;}
                if(standby.loadState==AudioDataLoadState.Unloaded&&!standby.LoadAudioData()){
                    Missing();return;
                }
            }
            if(standby&&standby.loadState==AudioDataLoadState.Failed){Missing();return;}
            if(preparing==index)return;
            ReleaseStandby();
            if(index<0||index==current)return;
            preparing=index;
            loading=Resources.LoadAsync<AudioClip>(paths[index]);
        }
        void Missing(){
            unavailable[preparing]=true;
            Debug.LogWarning("Skipping unavailable soundtrack clip "+paths[preparing]);
            if(wanted==preparing)Select(Step(wanted,1));
            ReleaseStandby();
        }
        void Retire(){
            source.Stop();source.clip=null;source.volume=0;
            if(clip)Resources.UnloadAsset(clip);
            clip=null;current=-1;sample=0;
            localGain=0;wasPlaying=stopped=announced=false;
        }
        // Leave the car at its normal mix. Open space in our own soundtrack
        // as the engine loads up, tyres slide or the driver brakes hard.
        internal static float DriveLevel(float throttle,float skid,float brake){
            float stress=Mathf.Clamp01(Mathf.Max((skid-.06f)*3.1f,(brake-.39f)*1.6f));
            return (.628f-.116f*Mathf.Clamp01(throttle))*(1-.41f*stress);
        }
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [DllImport("SimOptics")]static extern int SGMusicRequest(int command);
        [DllImport("SimOptics")]static extern int SGMusicRead(out int state,out int command,out int volume,
            out double position,out double duration,[Out] byte[] title,[Out] byte[] artist,int size);
        [DllImport("SimOptics")]static extern int SGMusicCover([Out] byte[] buffer,int capacity);
#endif
        Texture2D album;
        bool showCover;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        byte[] pixels;
#endif
        public Texture2D Artwork=>External&&showCover?album:null;
        internal void PutCover(byte[] rgba){
            if(!External||rgba==null||rgba.Length!=256*256*4)return;
            if(!album)album=new Texture2D(256,256,TextureFormat.RGBA32,true,false){
                name="Current record",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            album.SetPixelData(rgba,0);album.Apply(true,false);showCover=true;
        }
        void ClearCover(){
            showCover=false;
            if(album)VFX.Drop(album);
            album=null;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            pixels=null;
#endif
        }
        readonly byte[] utfTitle=new byte[1024],utfArtist=new byte[1024];
        readonly AudioPreferences prefs;
        internal readonly AudioSource source;
        readonly bool sandbox;
        AudioClip clip;
        Mode state=Mode.Closed;
        int pending=-1,queued=-1,sample,requestedVolume=-1,actualVolume=-1;
        float pollAt,changedAt,nextVolume,duckAt=-10,now;
        float localGain;
        double position,length;
        bool switching,localPaused,announced,restore,stopped;
        string title="",artist="",lastTrack="",lastArtist="";
        public int starts{get;private set;}
        public float AnnouncedAt{get;private set;}=-30;
        public bool External=>prefs.external;
        public bool Paused=>External?state==Mode.Paused:localPaused;
        public bool Playing=>External?state==Mode.Playing:source&&source.isPlaying&&!localPaused&&current==wanted&&!restart;
        public bool Audible=>Playing&&(External?Volume!=0&&Volume!=-2:localGain>.001f);
        public bool Blending=>External&&Audible;
        public bool Ready=>state==Mode.Playing||state==Mode.Paused||state==Mode.Idle;
        public bool Waiting=>pending==Connect||queued==Connect||switching;
        public Mode State=>state;
        public int Volume=>requestedVolume>=0?requestedVolume:actualVolume;
        public string Title=>External?(string.IsNullOrEmpty(title)?Status:title):wanted>=0?songs[wanted]:"原创音乐不可用";
        public string Artist=>External?string.IsNullOrEmpty(artist)?"Apple Music":artist:"SimGT     /     Original Soundtrack";
        public string Status=>Waiting?"正在连接…":state switch{
            Mode.Closed=>"音乐 App 未打开",Mode.Consent=>"等待连接",Mode.Denied=>"未获得控制权限",
            Mode.Idle=>"尚未播放",Mode.Busy=>"正在读取曲目…",Mode.Paused=>"已暂停",Mode.Playing=>"正在播放",
            _=>"此平台无法连接"};
        public float Duration=>External?(float)length:clip&&current==wanted&&!restart?clip.length:0;
        public float Seconds=>External?Mathf.Min(length>.01?(float)length:86400f,(float)position+(Playing?Mathf.Min(1.4f,now-changedAt):0)):
            clip&&current==wanted&&!restart?sample/(float)clip.frequency:0;
        public float Fraction=>Duration>0?Mathf.Clamp01(Seconds/Duration):0;
        public ClubMusic(Transform parent,AudioPreferences prefs,bool testing){
            this.prefs=prefs;sandbox=testing;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // Profiles copied from macOS must still play the built-in soundtrack.
            if(!testing)prefs.external=false;
#endif
            var host=VFX.Group("Club radio",parent);
            source=host.AddComponent<AudioSource>();
            source.loop=false;source.playOnAwake=false;source.spatialBlend=0;
            source.bypassReverbZones=true;source.priority=24;source.volume=0;
            AudioSettings.OnAudioConfigurationChanged+=Reopen;
        }
        void Reopen(bool changed){restore=true;}
        internal bool PauseOnQuit=>prefs.pauseOnExit&&External&&(Ready||state==Mode.Busy||pending==Poll);
        internal System.Collections.IEnumerator Leave(){
            if(sandbox||!PauseOnQuit)yield break;
            // Drain any small poll in flight, then send the idempotent
            // pause event. Never activate Music or request permissions here.
            requestedVolume=-1;queued=Pause;switching=false;
            float timeout=Time.realtimeSinceStartup+1.6f;
            while(Time.realtimeSinceStartup<timeout){
                Native();
                if(pending<0&&queued<0||state==Mode.Denied||state==Mode.Consent||state==Mode.Unavailable)break;
                yield return null;
            }
        }
        // A read-only connection check for an already opted-in account. No
        // launch, permission sheet, player action, playlist access or logging
        // of song titles. Exercise the same native path as normal polling.
        internal System.Collections.IEnumerator StatusProbe(){
            if(!External){Debug.Log("Music probe disconnected");yield break;}
            float until=Time.realtimeSinceStartup+6;
            do{
                Native();
                if(pending<0)break;
                yield return null;
            }while(Time.realtimeSinceStartup<until);
            Debug.Log("Music probe "+(pending>=0?"Timeout":state.ToString())+
                "  title="+(title.Length>0)+"  artist="+(artist.Length>0)+
                "  artwork="+showCover+"  duration="+(length>0)+"  volume="+actualVolume);
        }
        public void Dispose(){
            AudioSettings.OnAudioConfigurationChanged-=Reopen;ClearCover();
            ReleaseStandby();
            if(source){Retire();VFX.Drop(source.gameObject);}
        }
        public void Cue(){duckAt=now;}
        void Announce(){
            AnnouncedAt=now;starts++;
        }
        public void UseMusic(){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(!sandbox)return;
#endif
            if(Waiting)return;
            prefs.external=true;
            AnnouncedAt=-30;
            queued=Connect;pollAt=0;requestedVolume=-1;
        }
        public void UseLocal(){
            if(Waiting)return;
            if(External&&Playing){
                // Complete the source change only after Music has paused.
                switching=true;queued=Pause;
            }else Local();
        }
        void Local(){
            ClearCover();prefs.external=false;queued=-1;switching=false;
            requestedVolume=actualVolume=-1;lastTrack=lastArtist="";
            AnnouncedAt=-30;
        }
        public void Transport(int action){
            if(action<Previous||action>Next||Waiting)return;
            if(External){
                if(Ready)queued=action;
                else UseMusic();
            }else if(action==Toggle){
                localPaused=!localPaused;
                if(localPaused){AnnouncedAt=-30;}
            }else Select(Step(wanted,action==Next?1:-1));
        }
        public void VolumeRequest(int value){
            if(!External||!Ready||Volume<0)return;
            requestedVolume=Mathf.Clamp(value,0,100);nextVolume=now+.133f;
        }
        static string Decode(byte[] buffer){
            int n=Array.IndexOf(buffer,(byte)0);
            return Encoding.UTF8.GetString(buffer,0,n<0?buffer.Length:n).Replace('\n',' ').Replace('\r',' ').Replace('\t',' ').Trim();
        }
        internal void Received(Mode next,int action,int volume,double at,double duration,string track,string performer){
            pending=-1;
            if(!External)return;
            if(action>=100&&requestedVolume==action-100)requestedVolume=-1;
            if(action==Pause&&switching){
                switching=false;
                if(next==Mode.Paused||next==Mode.Idle||next==Mode.Closed){Local();return;}
            }
            pollAt=now+(next==Mode.Playing?.76f:next==Mode.Paused?1.26f:next==Mode.Idle?1.1f:2.55f);
            if(action>=Previous&&action<=Pause)pollAt=now+.17f;
            // The app can return an empty name or an old title for one
            // tick on a skip. Never re-announce mere pause or resume.
            bool loop=state==Mode.Playing&&next==Mode.Playing&&length>5&&position>=length-2.25&&at<1.85;
            if(next==Mode.Idle||next==Mode.Closed)lastTrack=lastArtist="";
            if(next!=Mode.Playing&&next!=Mode.Paused||track!=title||performer!=artist)showCover=false;
            state=next;actualVolume=volume;
            title=Ready?track:"";artist=Ready?performer:"";
            position=at;length=duration;changedAt=now;
            if(!Ready)requestedVolume=-1;
            if(next==Mode.Playing&&title.Length>0){
                if(title!=lastTrack||artist.Length>0&&lastArtist.Length>0&&artist!=lastArtist||loop)Announce();
                lastTrack=title;if(artist.Length>0)lastArtist=artist;
            }else AnnouncedAt=-30;
        }
        void Native(){
            if(sandbox)return;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if(state==Mode.Unavailable)return;
            try{
                if(pending>=0){
                    int reply=SGMusicRead(out var status,out var request,out var vol,out var t,out var len,utfTitle,utfArtist,utfTitle.Length);
                    if(reply==0)return;
                    var prior=state;
                    Received((Mode)status,request,vol,t,len,Decode(utfTitle),Decode(utfArtist));
                    if(reply==2&&External){
                        pixels??=new byte[256*256*4];
                        if(SGMusicCover(pixels,pixels.Length)!=0)PutCover(pixels);
                    }
                    if(prior!=state||request==Connect||request==Pause||reply==2)
                        Debug.Log("Music transport "+state+"  artwork="+showCover+(request==Pause?"  pause acknowledged="+(state==Mode.Idle||state==Mode.Paused):""));
                }
                if(!External)return;
                int send=queued;
                if(send<0&&requestedVolume>=0&&now>=nextVolume)send=100+requestedVolume;
                if(send<0&&now>=pollAt&&state!=Mode.Denied&&state!=Mode.Consent)send=Poll;
                if(send>=0&&SGMusicRequest(send)!=0){queued=-1;pending=send;}
            }catch(DllNotFoundException){Unsupported();}
            catch(EntryPointNotFoundException){Unsupported();}
#else
            Unsupported();
#endif
        }
        void Unsupported(){state=Mode.Unavailable;queued=pending=-1;switching=false;}
        public void Tick(float clock,float dt,bool driving,bool enabled,float master,float level){
            now=clock;
            if(External||pending>=0)Native();
            Playlist(driving);
            bool target=enabled&&!External&&!localPaused&&master>0&&prefs.music>0&&wanted>=0;
            if(restore){
                double began=FramePacer.measuring?Time.realtimeSinceStartupAsDouble:0;
                restore=false;source.Stop();source.clip=clip;stopped=wasPlaying=false;
                if(began>0)RouteTrace.current.musicMs+=(Time.realtimeSinceStartupAsDouble-began)*1000;
            }
            if(source.isPlaying)sample=source.timeSamples;
            else if(wasPlaying&&!stopped&&clip&&sample>clip.samples*.8f&&current==wanted&&!restart){
                // A real end of stream, not a pause or device reset.
                Select(Step(current,1));
                localGain=0;
            }
            bool changing=restart||current!=wanted;
            float left=clip?(clip.samples-sample)/(float)clip.frequency:0;
            int prime=target?(changing?wanted:left<5?Step(current,1):-1):-1;
            Prepare(prime);
            float desired=target&&!changing?master*prefs.music*.01f*level:0;
            float rate=desired>localGain?3.8f:changing||!target?33:13;
            localGain=Mathf.Lerp(localGain,desired,1-Mathf.Exp(-rate*dt));
            if(External||master<=0||prefs.music<=0)localGain=0;
            if((changing||!target)&&localGain<.00075f){
                localGain=0;source.volume=0;
                if(changing&&clip){
                    if(current!=wanted)Retire();
                    else{
                        source.Stop();sample=0;stopped=wasPlaying=announced=false;
                    }
                    restart=false;
                }else if(source.isPlaying){
                    source.Pause();stopped=true;
                }
            }
            if(target&&!clip&&standby&&preparing==wanted&&standby.loadState==AudioDataLoadState.Loaded){
                clip=standby;standby=null;current=preparing;preparing=-1;
                source.clip=clip;restart=false;sample=0;left=clip.length;
            }
            if(target&&clip&&current==wanted&&!restart&&!source.isPlaying){
                if(stopped)source.UnPause();
                if(!source.isPlaying){
                    source.Play();
                    if(sample>0)source.timeSamples=Mathf.Min(clip.samples-1,sample);
                }
                stopped=false;
            }
            // One physical voice: taper the outgoing tail and fade the new
            // downbeat up only after the previous voice is completely silent.
            float duck=1-.122f*Mathf.Exp(-Mathf.Max(0,now-duckAt)*5.9f);
            source.volume=localGain*duck*Mathf.SmoothStep(0,1,left/.74f);
            wasPlaying=source.isPlaying;
            if(wasPlaying&&target&&current==wanted&&!restart&&!announced&&source.volume>.001f){
                Announce();announced=true;
            }
        }
        internal void Simulate(Mode mode,string track,string name,double at,double duration,int volume=54,int action=Poll){
            if(!sandbox)return;
            prefs.external=true;queued=-1;
            Received(mode,action,volume,at,duration,track,name);
        }
    }
}
