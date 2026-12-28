using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SimGT
{
    public sealed partial class ClubGame
    {
        Keyboard textDevice;
        Keyboard NameDevice=>inspecting?controls.trialKeys:Keyboard.current;
        string NameClipboard=>inspecting?trialPaste:GUIUtility.systemCopyBuffer;
        string entry,composition="";
        bool EditingName=>entry!=null;
        bool composingChanged;
        int caret,anchor;
        int SelectionStart=>Mathf.Min(caret,anchor);
        int SelectionEnd=>Mathf.Max(caret,anchor);
        float repeatDelete;
        Vector2 candidateAt;
#if ENABLE_LEGACY_INPUT_MANAGER
        IMECompositionMode priorMode;
#endif
        void BindProfileInput(Keyboard k){
            EndProfileInput();
            if(k==null||!k.added)return;
            textDevice=k;
            k.onTextInput+=CommittedLetter;
            k.onIMECompositionChange+=ComposeName;
            if(inspecting)return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // With both backends active, IMGUI's Auto mode can disable
            // composition on a custom-drawn field. Take focus explicitly.
            // All actual text still comes from Keyboard.onTextInput.
            priorMode=Input.imeCompositionMode;
            Input.imeCompositionMode=IMECompositionMode.On;
#endif
            k.SetIMEEnabled(true);
            PositionCandidate(574);
        }
        void EndProfileInput(){
            if(textDevice!=null){
                textDevice.onTextInput-=CommittedLetter;
                textDevice.onIMECompositionChange-=ComposeName;
                if(!inspecting){
                    if(textDevice.added)textDevice.SetIMEEnabled(false);
#if ENABLE_LEGACY_INPUT_MANAGER
                    Input.imeCompositionMode=priorMode;
#endif
                }
                textDevice=null;
            }
            composition="";
            candidateAt=Vector2.negativeInfinity;
            composingChanged=false;repeatDelete=0;
        }
        void PositionCandidate(float x){
            // The Input System expects top-left screen pixels on both
            // desktop platforms. Follow the caret and any window resize.
            Vector2 pos=Actions.Origin+new Vector2(x,388)*Actions.Scale;
            if(pos==candidateAt)return;
            candidateAt=pos;
            if(!inspecting&&textDevice!=null&&textDevice.added)
                textDevice.SetIMECursorPosition(pos);
        }
        void ComposeName(IMECompositionString s){
            if(!EditingName)return;
            composition=s.ToString();composingChanged=true;
        }
        static bool NameCommand(Keyboard k)=>k!=null&&
            (k.ctrlKey.isPressed||k.leftCommandKey.isPressed||k.rightCommandKey.isPressed)&&!k.altKey.isPressed;
        void CommittedLetter(char c){
            if(!EditingName||char.IsControl(c)||NameCommand(textDevice))return;
            // Some IMEs do not send an empty preedit after committing.
            if(composition.Length>0){composition="";composingChanged=true;}
            AddLetter(c);
        }
        void MoveCaret(int to,bool extend=false){
            caret=Mathf.Clamp(to,0,entry.Length);
            if(!extend)anchor=caret;
        }
        void AddLetter(char c)=>InsertName(c.ToString());
        void InsertName(string text){
            if(!EditingName||string.IsNullOrEmpty(text)||composition.Length>0)return;
            string prefix=entry.Substring(0,SelectionStart),suffix=entry.Substring(SelectionEnd);
            // Bound clipboard input and reserve space for the untouched tail.
            string next=DriverCard.Filter(prefix+(text.Length>128?text.Substring(0,128):text),
                DriverCard.MaxWidth-DriverCard.Width(suffix));
            if(next.Length==prefix.Length)return;
            entry=DriverCard.Filter(next+suffix);
            MoveCaret(next.Length);
        }
        void EraseName(bool forward=false){
            if(!EditingName||composition.Length>0)return;
            if(caret==anchor)MoveCaret(caret+(forward?1:-1),true);
            int start=SelectionStart;
            entry=entry.Remove(start,SelectionEnd-start);
            MoveCaret(start);
        }
        void EditName(){
            entry=outfit.name=="DRIVER"?"":outfit.name;
            anchor=0;caret=entry.Length;
            BindProfileInput(NameDevice);
            ResetUI();inputEntry=Time.frameCount;
        }
        void FinishName(bool use){
            if(!EditingName||use&&(composition.Length>0||entry.Trim().Length==0))return;
            if(use)outfit.name=entry.Trim();
            EndProfileInput();entry=null;ResetUI(1);inputEntry=Time.frameCount;
        }
        void ReadName(float dt){
            var k=NameDevice;
            if(k!=textDevice)BindProfileInput(k);
            // A candidate can clear and commit earlier in the same input
            // update as Enter, Escape or Backspace. Consume that key once.
            bool busy=composition.Length>0||composingChanged;
            composingChanged=false;
            bool key=k!=null&&k.anyKey.wasPressedThisFrame;
            if(!controls.withPad||key||busy){
                controls.navX=controls.navY=controls.focusStep=0;
                controls.back=controls.accept=false;
            }
            if(k==null||busy){repeatDelete=0;return;}
            bool command=NameCommand(k),extend=k.shiftKey.isPressed;
            if(k.escapeKey.wasPressedThisFrame){FinishName(false);return;}
            if(k.enterKey.wasPressedThisFrame||k.numpadEnterKey.wasPressedThisFrame){FinishName(true);return;}
            if(command&&k.aKey.wasPressedThisFrame){anchor=0;caret=entry.Length;}
            else if(command&&k.vKey.wasPressedThisFrame||extend&&k.insertKey.wasPressedThisFrame){
                InsertName(NameClipboard);
            }else if(k.leftArrowKey.wasPressedThisFrame)
                MoveCaret(!extend&&anchor!=caret?SelectionStart:caret-1,extend);
            else if(k.rightArrowKey.wasPressedThisFrame)
                MoveCaret(!extend&&anchor!=caret?SelectionEnd:caret+1,extend);
            else if(k.homeKey.wasPressedThisFrame)MoveCaret(0,extend);
            else if(k.endKey.wasPressedThisFrame)MoveCaret(entry.Length,extend);
            if(k.backspaceKey.wasPressedThisFrame||k.deleteKey.wasPressedThisFrame){
                EraseName(k.deleteKey.wasPressedThisFrame);
                repeatDelete=.41f;
            }else if(repeatDelete>0&&(k.backspaceKey.isPressed||k.deleteKey.isPressed)){
                repeatDelete-=dt;
                if(repeatDelete<=0){EraseName(k.deleteKey.isPressed);repeatDelete=.075f;}
            }else repeatDelete=0;
        }
        void NameField(){
            // Keep the edit line, its prefixes, candidate composition and
            // caret on a single shaping path if a name falls outside the
            // baked menu repertoire. No partial replacement of user input.
            nativeLayout=composition.Length>0||entry.Length>0&&menuGlyphs!=null&&
                !menuGlyphs.Layout(entry,Face.Medium,32,out _);
            try{DrawNameField();}finally{nativeLayout=false;}
        }
        void DrawNameField(){
            bool ime=composition.Length!=0;
            const float x=574,y=314,h=85;
            var field=new Rect(545,y,830,h);
            Panel(field.x,field.y,field.width,field.height,23,Shade(.37f));
            if(!ime&&controls.press&&field.Contains(controls.pointer)&&inputEntry!=Time.frameCount){
                int index=0;float last=0;
                while(index<entry.Length){
                    float next=Measure(entry.Substring(0,index+1),32,Face.Medium);
                    if(controls.pointer.x<x+(last+next)*.5f)break;
                    last=next;index++;
                }
                MoveCaret(index);
            }
            string before=entry.Substring(0,SelectionStart),after=entry.Substring(SelectionEnd);
            int size=ime?Mathf.FloorToInt(FitLabel(before+composition+after,32,748,Face.Medium)):32;
            float start=x+Measure(before,size,Face.Medium);
            float end=start;
            if(ime){
                end+=Measure(composition,size,Face.Medium);
                Type(before,x,y,765,h,size,frost,Face.Medium);
                Type(composition,start,y,765,h,size,honey,Face.Medium);
                Type(after,end,y,765,h,size,frost,Face.Medium);
                Box(start,379,end-start,1.7f,honey);
            }else{
                end=x+Measure(entry.Substring(0,SelectionEnd),size,Face.Medium);
                if(end>start)Panel(start-1,332,end-start+3,49,5,A(acid,.35f));
                if(entry.Length==0)Word("请输入车手名",x+7,341,24,slate);
                else Type(entry,x,y,765,h,size,frost,Face.Medium);
            }
            float pen=ime||caret>anchor?end:start;
            if(ime||Mathf.Sin(interfaceClock*5)>0)Box(pen+1,338,2.2f,38,ice);
            PositionCandidate(pen);
        }
    }
}
