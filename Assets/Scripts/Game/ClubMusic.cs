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
        const string LocalTrack="Harbour Run";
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
        float pollAt,changedAt,nextVolume,duckAt=-10,pausedAt,now;
        float localGain;
        double position,length;
        bool switching,localPaused,armed,announced,restore,stopped;
        string title="",artist="",lastTrack="",lastArtist="";
        public int starts{get;private set;}
        public float AnnouncedAt{get;private set;}=-30;
        public bool External=>prefs.external;
        public bool Paused=>External?state==Mode.Paused:localPaused;
        public bool Playing=>External?state==Mode.Playing:source&&source.isPlaying&&!localPaused;
        public bool Audible=>Playing&&(External?Volume!=0&&Volume!=-2:localGain>.001f);
        public bool Blending=>External&&Audible;
        public bool Ready=>state==Mode.Playing||state==Mode.Paused||state==Mode.Idle;
        public bool Waiting=>pending==Connect||queued==Connect||switching;
        public Mode State=>state;
        public int Volume=>requestedVolume>=0?requestedVolume:actualVolume;
        public string Title=>External?(string.IsNullOrEmpty(title)?Status:title):LocalTrack;
        public string Artist=>External?string.IsNullOrEmpty(artist)?"Apple Music":artist:"SimGT     /     Original Soundtrack";
        public string Status=>Waiting?"正在连接…":state switch{
            Mode.Closed=>"音乐 App 未打开",Mode.Consent=>"等待连接",Mode.Denied=>"未获得控制权限",
            Mode.Idle=>"尚未播放",Mode.Busy=>"正在读取曲目…",Mode.Paused=>"已暂停",Mode.Playing=>"正在播放",
            _=>"此平台无法连接"};
        public float Duration=>External?(float)length:clip?clip.length:0;
        public float Seconds=>External?Mathf.Min(length>.01?(float)length:86400f,(float)position+(Playing?Mathf.Min(1.4f,now-changedAt):0)):
            clip?sample/(float)clip.frequency:0;
        public float Fraction=>Duration>0?Mathf.Clamp01(Seconds/Duration):0;
        public ClubMusic(Transform parent,AudioPreferences prefs,bool testing){
            this.prefs=prefs;sandbox=testing;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // Profiles copied from macOS must still play the built-in soundtrack.
            if(!testing)prefs.external=false;
#endif
            var host=VFX.Group("Club radio",parent);
            source=host.AddComponent<AudioSource>();
            source.loop=true;source.playOnAwake=false;source.spatialBlend=0;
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
            if(source){source.Stop();source.clip=null;VFX.Drop(source.gameObject);}
            clip=null;
        }
        public void Cue(){duckAt=now;}
        void Announce(){
            AnnouncedAt=now;starts++;announced=true;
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
            ClearCover();prefs.external=false;queued=-1;switching=false;localPaused=false;
            requestedVolume=actualVolume=-1;lastTrack=lastArtist="";
            AnnouncedAt=-30;announced=false;
        }
        public void Transport(int action){
            if(action<Previous||action>Next||Waiting)return;
            if(External){
                if(Ready)queued=action;
                else UseMusic();
            }else if(action==Toggle){
                localPaused=!localPaused;
                if(localPaused){AnnouncedAt=-30;announced=false;}
            }else if(clip){
                // With one original recording, both track keys restart it.
                sample=0;localPaused=false;announced=false;
                if(source.clip)source.timeSamples=0;
            }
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
        public void Tick(float clock,float dt,bool lounge,float master){
            now=clock;
            if(External||pending>=0)Native();
            bool target=!External&&!localPaused&&lounge&&master>0&&prefs.music>0;
            if(target&&!clip){
                clip=Resources.Load<AudioClip>("Audio/HarbourRun");
                source.clip=clip;
                if(clip&&clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
            }
            if(!clip||clip.loadState!=AudioDataLoadState.Loaded)return;
            if(restore){
                double began=FramePacer.measuring?Time.realtimeSinceStartupAsDouble:0;
                restore=false;source.clip=clip;source.Stop();stopped=false;
                if(sample>0)source.timeSamples=Mathf.Min(clip.samples-1,sample);
                if(began>0)RouteTrace.current.musicMs+=(Time.realtimeSinceStartupAsDouble-began)*1000;
            }
            if(target&&!source.isPlaying){
                if(stopped)source.UnPause();
                if(!source.isPlaying){
                    source.Play();
                    if(sample>0)source.timeSamples=Mathf.Min(clip.samples-1,sample);
                }
                stopped=false;
            }
            float desired=target?prefs.music*.01f*master:0;
            float response=target?(desired>localGain?4.9f:10):External||localPaused?22:6.92f;
            localGain=Mathf.Lerp(localGain,desired,1-Mathf.Exp(-response*dt));
            float duck=1-.122f*Mathf.Exp(-Mathf.Max(0,now-duckAt)*5.9f);
            source.volume=localGain*duck;
            if(source.isPlaying){
                int playhead=source.timeSamples;
                bool wrapped=sample>clip.samples*.83f&&playhead<clip.samples*.18f;
                if(target&&playhead>0&&localGain>.001f&&(!armed||wrapped||!announced)){
                    if(!armed||wrapped||!announced&&sample<=0)Announce();
                    armed=announced=true;
                }
                sample=playhead;
                if(!target&&localGain<.00062f){
                    source.Pause();source.volume=0;stopped=true;localGain=0;pausedAt=now;
                }
            }
            // Preserve a quick return to the paddock. After a full event
            // begin at the opening downbeat on returning to the home map.
            if(stopped&&armed&&!lounge&&now-pausedAt>12){
                source.Stop();stopped=false;armed=announced=false;sample=0;
            }
        }
        internal void Simulate(Mode mode,string track,string name,double at,double duration,int volume=54,int action=Poll){
            if(!sandbox)return;
            prefs.external=true;queued=-1;
            Received(mode,action,volume,at,duration,track,name);
        }
    }
}
