using System;
using System.Text;
#if SIMGT_DRIVE
using Mathf=SimGT.NXReplayMath;
#else
using UnityEngine;
#endif

namespace SimGT
{
    // The registration belongs to the driver. A loaner or a second copy of
    // the car never duplicates it into an A/B/C tuning slot.
    [Serializable]
    public struct Registration : IEquatable<Registration>
    {
        public int style,region;
        public string text;
        public const string Provinces="京津沪渝冀豫云辽黑湘皖鲁新苏浙赣鄂桂甘晋蒙陕吉闽贵粤青藏川宁琼港澳";
        public static readonly string[] District={"品川","横浜","名古屋","京都","大阪","神戸","多摩","練馬","富士山","札幌","筑波","湘南"};
        public static readonly string[] Options={"俱乐部白","黑底金字","蓝牌","渐变绿牌","日本白牌","欧式长牌","美式短牌","保留原车"};
        public const int Factory=7;
        public bool NumberOnly=>style==4;
        public bool Mainland=>style==2||style==3;
        public int Capacity=>style switch{2=>6,3=>7,4=>4,6=>7,_=>8};
        public int Regions=>style switch{4=>District.Length,2 or 3=>Provinces.Length,_=>0};
        public string Region=>Regions==0?"":NumberOnly?District[region]:Provinces[region].ToString();
        public bool CanUse=>style==Factory||(!string.IsNullOrEmpty(text)&&(!Mainland||text.Length==Capacity&&text[0]>='A'&&text[0]<='Z'));
        public bool Equals(Registration other)=>other.style==style&&other.region==region&&other.text==text;
        public string Normalize(string source){
            var b=new StringBuilder(8);
            foreach(char input in source??""){
                if(b.Length>=Capacity)break;
                char c=char.ToUpperInvariant(input>='！'&&input<='～'?(char)(input-0xfee0):input);
                bool digit=c>='0'&&c<='9',letter=c>='A'&&c<='Z';
                if(Mainland&&b.Length==0&&!letter)continue;
                if(!digit&&!(letter&&!NumberOnly)&&!(!Mainland&&!NumberOnly&&c=='-'))continue;
                b.Append(c);
            }
            return b.ToString();
        }
        public void Validate(){
            style=Mathf.Clamp(style,0,Factory);
            region=Regions==0?0:Mathf.Clamp(region,0,Regions-1);
            text=Normalize(text);
            if(!CanUse||string.IsNullOrEmpty(text))text=style switch{2=>"A007GT",3=>"AD00007",4=>"0007",_=>"SIM-GT"};
        }
        public static Registration ForCar(DriverCard card,int car,int driver){
            if(card!=null){var personal=card.plate;personal.Validate();return personal;}
            if(driver<1)return new Registration{style=0,text="SIM-GT"};
            // Stable opponent registration even if the order changes during
            // replay. The driver digit also disambiguates one-make races.
            int code=(389+driver*151+car*617)%1000;
            var rival=new Registration{style=new[]{0,4,6,2,5,1,4,0}[driver%8],region=(driver*5+car)%11};
            rival.text=rival.style switch{
                2=>"A"+driver.ToString()+code.ToString("D3")+"S",
                4=>driver.ToString()+code.ToString("D3"),
                _=>((char)('A'+driver)).ToString()+"G-"+driver+code.ToString("D3")
            };
            rival.Validate();return rival;
        }
    }
}
