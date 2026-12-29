using System;
using UnityEngine;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Texture2D transportTriangle;
        // Use the same approved tile as the application icon. Holding a
        // reference avoids a second resource, file read or texture upload.
        [SerializeField] Texture2D soundtrackCover;
        Texture2D PlayingCover=>music.External?music.Artwork:soundtrackCover;
        static readonly Color recordNavy=VFX.Hex(0x0b173b);

        static readonly Color radioIce=VFX.Hex(0x8ed9ff),radioRose=VFX.Hex(0xff91a9);
        const float RecordPeriod=20f;
        float RecordAngle=>discTime*(360f/RecordPeriod);
        Color RadioAccent=>music.External?radioRose:radioIce;
        float discTime;
        int currentSong;
        float titleAge=10;
        void MusicCommand(int command){
            if(music.External&&!music.Ready){
                if(page==Page.Home||page==Page.Pause){OpenRadio();return;}
                if(page!=Page.Setup||optionTab!=4)return;
            }
            music.Transport(command);music.Cue();
        }
        void OpenRadio(){
            optionFrom=page;optionTab=4;Change(Page.Setup);
        }
        string MusicClock(float seconds){
            int t=Mathf.FloorToInt(Mathf.Max(0,seconds));
            return $"{t/60}:{t%60:00}";
        }
        // Render metadata as literal, bounded text. Long names cannot run
        // into the controls. Keep surrogate pairs together when truncating.
        void SongLine(string value,float x,float y,float w,float h,int size,Color tint,bool strong){
            if(string.IsNullOrEmpty(value))return;
            bool latin=true;
            foreach(char c in value)if(c>0x24f&&c!='·'){latin=false;break;}
            var f=latin?(strong?Face.Headline:Face.Inter):(strong?Face.Medium:Face.CN);
            if(Measure(value,size,f)>w){
                int lo=0,hi=value.Length;
                while(lo+1<hi){
                    int j=(lo+hi)/2;
                    if(Measure(value.Substring(0,j)+"…",size,f)>w)hi=j;else lo=j;
                }
                if(lo>0&&char.IsHighSurrogate(value[lo-1]))lo--;
                value=value.Substring(0,lo).TrimEnd()+"…";
            }
            Type(value,x,y,w,h,size,tint,f);
        }
        void RecordMark(float cx,float cy,float size){
            Color color=RadioAccent;
            Dot(cx,cy+1,size+1.5f,Shade(.84f));
            Dot(cx,cy,size,A(pearl,.63f));Dot(cx,cy,size-1.5f,ink);
            for(int j=1;j<=3;j++)Rim(cx-size+j*size*.121f,cy-size+j*size*.121f,2*size*(1-j*.121f),2*size*(1-j*.121f),size*(1-j*.121f),Snow(.122f));
            var cover=PlayingCover;
            if(cover){
                bool club=!music.External;
                float radius=size*(club?.784f:.733f);
                if(club)Dot(cx,cy,radius,recordNavy);
                float angle=RecordAngle;
                var before=GUI.matrix;
                GUIUtility.RotateAroundPivot(angle,new Vector2(x0+cx*unit,y0+cy*unit));
                Photo(cover,cx-radius,cy-radius,radius*2,radius*2,Color.white,radius);
                GUI.matrix=before;
                Rim(cx-radius,cy-radius,radius*2,radius*2,radius,Snow(.37f));
                if(club){
                    float a=angle*Mathf.Deg2Rad;
                    float ring=size*.884f;
                    for(int i=0;i<5;i++){
                        Dot(cx+Mathf.Cos(a)*ring,cy+Mathf.Sin(a)*ring,size*.036f,Snow(.84f-i*.155f));
                        a-=.082f;
                    }
                }else{
                    Dot(cx,cy,size*.08f,ink);Dot(cx,cy,1.28f,Snow(.68f));
                }
                return;
            }
            Dot(cx,cy,.486f*size,color);Dot(cx,cy,.156f*size,ink);
            float u=RecordAngle*Mathf.Deg2Rad;
            Dot(cx+Mathf.Cos(u)*size*.35f,cy+Mathf.Sin(u)*size*.35f,1.76f,Snow(.93f));
        }
        void PlayingMark(float x,float y,float h){
            for(int j=0;j<5;j++){
                float t=music.Playing?.27f+.73f*Mathf.Abs(Mathf.Sin(4.62f*discTime+j*.88f)*Mathf.Cos(1.72f*discTime-j*.61f)):.2f;
                Panel(x+j*6.3f,y-h*t*.5f,3.28f,h*t,1.65f,RadioAccent);
            }
        }
        bool PlayerKey(float x,float cy,int key,bool available=true,float scale=1){
            float w=54*scale;
            bool ok=Hit(new Rect(x-w*.5f,cy-w*.5f,w,w),out bool focus,false,available);
            bool toggle=key==ClubMusic.Toggle;
            float u=available?Hover(focus,ok):0;
            Color tint=toggle?ink:Color.Lerp(pearl,ink,u);
            if(!available)tint=toggle?ink:slate;
            if(toggle||u>.001f)Dot(x,cy,(toggle?23:21)*scale,toggle?Color.Lerp(available?frost:slate,RadioAccent,u):Snow(u));
            if(toggle&&music.Playing){
                for(int j=-1;j<=1;j+=2)Panel(x+(j*4.47f-2.05f)*scale,cy-8.1f*scale,4.1f*scale,16.2f*scale,1.3f*scale,tint);
            }else{
                if(!transportTriangle)transportTriangle=Pattern(88,96,(s,t)=>Mathf.Clamp01(92*((1-s)*.50f-Mathf.Abs(t-.50f))));
                int dir=key==ClubMusic.Previous?-1:1;
                float r=(toggle?8.75f:7.61f)*scale;
                float center=x+dir*(toggle?2:-2)*scale;
                var matrix=GUI.matrix;
                if(dir<0)GUIUtility.RotateAroundPivot(180,new Vector2(x0+center*unit,y0+cy*unit));
                Image(transportTriangle,center-r*.89f,cy-r,1.78f*r,2*r,tint);
                GUI.matrix=matrix;
                if(!toggle)Panel(x+(dir*7.1f-1.56f)*scale,cy-r,3.12f*scale,2*r,1.15f*scale,tint);
            }
            return ok;
        }
        // The strip is part of the bottom dock. Its controls stay reachable
        // after the one-time track notification has faded away.
        void MusicStrip(float x,float y,float w){
            float keep=opacity;
            float reveal=Reveal(.049f,.39f);
            y+=14*(1-reveal);opacity*=reveal;
            const float h=85;
            bool tune=Hit(new Rect(x,y,w-195,h),out bool hot);
            float focus=Hover(hot,tune);
            Panel(x,y+4,w,h,27,Shade(.31f));
            Panel(x,y,w,h,27,A(nightInk,.816f));
            Rim(x,y,w,h,27,Snow(.245f+.48f*focus));
            RecordMark(x+47,y+42,28);
            SongLine(music.Title,x+94,y+11,w-297,32,22,porcelain,true);
            SongLine(hot?"音乐与声音   ›":music.External?music.Ready?music.Artist:"点击连接 Apple Music":"SimGT    /    Original Soundtrack",
                x+94,y+43,w-309,24,16,hot?RadioAccent:mistGrey,false);
            Panel(x+95,y+71,w-315,2,1,Snow(.18f));
            Panel(x+95,y+71,(w-315)*music.Fraction,2,1,RadioAccent);
            bool seek=!music.External||music.Ready;
            if(PlayerKey(x+w-159,y+42,ClubMusic.Previous,seek))MusicCommand(ClubMusic.Previous);
            if(PlayerKey(x+w-98,y+42,ClubMusic.Toggle,!music.Waiting))MusicCommand(ClubMusic.Toggle);
            if(PlayerKey(x+w-37,y+42,ClubMusic.Next,seek))MusicCommand(ClubMusic.Next);
            opacity=keep;
            if(tune)OpenRadio();
        }
        void ListeningRoom(float x,float y,float w){
            var a=pilot.audio;
            const float h=57.45f;
            Range(x,y,w,h,"游戏总音量",ref pilot.volume,0,100,"%",5);y+=h;
            Range(x,y,w,h,"发动机与变速箱",ref a.engine,0,100,"%",5);y+=h;
            Range(x,y,w,h,"轮胎滑移",ref a.tyre,0,100,"%",5);y+=h;
            Range(x,y,w,h,"路面、风声与雨声",ref a.road,0,100,"%",5);y+=h;
            Range(x,y,w,h,"对手车辆",ref a.traffic,0,100,"%",5);y+=h;
            Range(x,y,w,h,"界面与比赛提示",ref a.cues,0,100,"%",5);y+=h;
            Range(x,y,w,h,"原创音乐",ref a.music,0,100,"%",5);y+=h;
#if !UNITY_STANDALONE_WIN
            Range(x,y,w,h,"听歌时的行车音量",ref a.blend,35,100,"%",5);y+=h;
#endif
            Toggle(x,y,w,h,"切歌时显示曲名",ref a.titles);y+=h;
#if !UNITY_STANDALONE_WIN
            Toggle(x,y,w,h,"退出游戏时暂停 Apple Music",ref a.pauseOnExit);y+=h;
#endif
            if(Button(x+14,y+8,w-28,53,"恢复标准混音",false,true,20)){
                pilot.volume=70;a.Restore();Notice("已恢复游戏音量与混音");
            }
            float left=1042,span=756;
            bool apple=music.External;
            Color accent=RadioAccent;
            Letter(apple?"APPLE MUSIC":"SIMGT     /     ORIGINAL",left,275,525,26,18,accent);
            Letter(music.Playing?"NOW PLAYING":music.Paused?"PAUSED":"PLAYER",left+512,275,span-512,26,16,mistGrey,Align.R);
            RecordMark(left+59,385,57);
            SongLine(music.Title,left+140,325,span-162,56,33,frost,true);
            SongLine(music.Artist,left+141,384,span-159,34,20,cloud,false);
            Panel(left,471,span,3,1.5f,Snow(.174f));
            if(music.Fraction>0)Panel(left,471,span*music.Fraction,3,1.5f,accent);
            Letter(MusicClock(music.Seconds),left,480,140,29,17,frost);
            Letter(music.Duration>0?MusicClock(music.Duration):"–:––",left+span-140,480,140,29,17,frost,Align.R);
            PlayingMark(left+5,541,35);
            bool active=apple?music.Ready:!InEvent||!InStudy&&!race.demo;
            if(PlayerKey(1325,541,ClubMusic.Previous,active,1.19f))MusicCommand(ClubMusic.Previous);
            if(PlayerKey(1420,541,ClubMusic.Toggle,active,1.32f))MusicCommand(ClubMusic.Toggle);
            if(PlayerKey(1515,541,ClubMusic.Next,active,1.19f))MusicCommand(ClubMusic.Next);
#if UNITY_STANDALONE_WIN
            Word("主页和赛道分别轮播原创音乐，起步后切入行车曲目。",left,600,21,pearl,span);
            Word("在「原创音乐」中调整音量，不影响比赛音效。",left,647,19,cloud,span);
            if(Button(left,717,span,62,"从头播放",false,active,21))music.RestartSong();
#else
            if(apple&&music.Ready){
                int v=Mathf.Max(0,music.Volume);
                if(Range(left-14,593,span+28,61,"音乐 App 音量",ref v,0,100,"%",5,music.Volume==-2?"已静音":null,music.Volume>=0))music.VolumeRequest(v);
                Word("此项直接调节 Mac 的音乐 App，不改变系统音量。",left,663,19,cloud,span);
                if(Button(left,717,span,62,music.Playing?"暂停 Apple Music 并切回原创音乐":"切回原创音乐",false,!music.Waiting,21))music.UseLocal();
            }else{
                bool deny=apple&&music.State==ClubMusic.Mode.Denied;
                Word(apple?deny?"请在系统设置的「隐私与安全性」中打开「自动化」。":"连接后可在比赛和回放中继续播放音乐。":
                    InStudy?"驾照教学期间暂停原创音乐。":"主页和赛道分别轮播原创音乐，起步后切入行车曲目。",left,600,21,pearl,span);
                Word(deny?"允许 SimGT 控制音乐，然后点重新连接。":
                    "连接 Apple Music 时，macOS 会询问是否允许控制音乐 App。",left,647,19,cloud,span);
                if(Button(left,717,apple?367:span,62,music.Waiting?"正在连接…":apple?"重新连接":"连接 Apple Music",true,!music.Waiting,21))music.UseMusic();
                if(apple&&Button(left+389,717,367,62,"使用原创音乐",false,!music.Waiting,21))music.UseLocal();
            }
#endif
            Box(left,809,span,1,Snow(.21f));
            Word(controls.withPad?"按住右摇杆键 + 方向键左、上、右    上一首、播放或暂停、下一首":"U   上一首           I   播放或暂停           O   下一首",left,845,20,cloud,span);
        }
        void MusicOverlay(){
            if(hidden||!pilot.audio.titles||titleAge>=4.55f||!music.Audible)return;
            if(page==Page.Home||page==Page.Pause||page==Page.Setup&&optionTab==4||page==Page.Busy||page==Page.Photo||page==Page.Confirm)return;
            float enter=EaseOut(titleAge/.36f),exit=EaseOut((4.55f-titleAge)/.58f);
            float y=104-edgeY*.5f;
            if(page==Page.Run){
                if(!hud||!started||race.time<1.22f||scoreboard||controls.rank)return;
                y=(ShowRearFeed?169:42)-edgeY*.624f;
            }
            float x=721;
            float save=opacity;opacity=enter*exit;
            y-=(1-enter)*9;
            Panel(x,y,478,71,13,Shade(.824f));
            Panel(x+2,y+11,3,49,1.5f,RadioAccent);
            if(PlayingCover)RecordMark(x+38,y+35,26);else PlayingMark(x+23,y+35,34);
            SongLine(music.Title,x+73,y+7,378,31,22,frost,true);
            SongLine(music.Artist,x+73,y+36,378,26,16,mistGrey,false);
            opacity=save;
        }
        void RadioClock(float dt){
            // Bound the clock on a whole turn so pausing and resuming retain phase.
            if(music.Playing)discTime=Mathf.Repeat(discTime+dt,RecordPeriod);
            if(currentSong!=music.starts){currentSong=music.starts;titleAge=0;}
            if(titleAge>=4.55f)return;
            bool reserved=page==Page.Run&&(!started||race.time<1.22f||Player.lastSector>0&&race.time-Player.lastSplitAt<3.53f);
            if(reserved||elapsedToast>0||page==Page.Busy){
                titleAge=titleAge>.62f?10:0;return;
            }
            titleAge+=dt;
        }
    }
}
