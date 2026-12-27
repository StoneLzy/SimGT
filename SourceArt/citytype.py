"""Typeset the bilingual placards for the urban course. All non-directional
display brands are in-house lettering for the circuit. Noto & Barlow OFL."""
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
from fontTools.ttLib import TTFont
root=Path(__file__).resolve().parents[1]/'Assets/Resources'
font=root/'Style'
places=[
 ('芝公園','Shibakoen'),('芝浦','Shibaura'),('汐留','Shiodome'),('新橋','Shimbashi'),
 ('銀座','Ginza'),('虎ノ門','Toranomon'),('大門','Daimon'),('東京タワー','Tokyo Tower'),
 ('霞が関','Kasumigaseki'),('浜崎橋','Hamazakibashi'),('竹芝','Takeshiba'),('日比谷','Hibiya'),
 ('都心環状','Inner Loop'),('湾岸線','Bayshore'),('出口','EXIT'),('合流注意','Merge'),
 ('速度注意','SLOW'),('左カーブ','Left curve'),('右カーブ','Right curve'),('非常電話','Emergency phone'),
 ('東京高速','TOKYO'),('本線','MAIN'),('ピット入口','PIT ENTRY'),('トンネル','Tunnel')]
brands=[
 ('北斗電工','HOKUTO'),('光栄製薬','KOEI'),('東都工業','TOHTO'),('新浜不動産','SHINHAMA'),
 ('青葉ホテル','AOBA HOTEL'),('西海石油','SEIKAI OIL'),('櫻井興産','SAKURAI'),('南風旅行','MINAMI'),
 ('金星自動車','KINSEI AUTO'),('高陽精機','KOYO'),('銀河通信','GINGA'),('東海損保','SEA LIFE'),
 ('プラザ芝','SHIBA PLAZA'),('汐留百貨','SHIODOME'),('千代田情報','CHIYODA'),('東都新報','TOKYO NEWS'),
 ('白波商船','SHIRANAMI'),('港みらい','MIRAI'),('山手倉庫','YAMANOTE'),('有明商会','ARIAKE'),
 ('新星銀行','SHINSEI'),('月島時計','TSUKISHIMA'),('東都放送','TOHTO TV'),('三葉運輸','MITSUBA')]
colors=['#144f8d','#b31e26','#1d344c','#ece9e0','#134561','#cd3827','#eceae7','#1857a1',
    '#efede6','#044942','#d3e4eb','#19619c','#c9261e','#f3efe5','#107380','#dae4e2']
if __name__=='__main__':
    table=TTFont(font/'NotoMedium.ttf').getBestCmap()
    alltext=places+brands
    assert not set(''.join(a for a,b in alltext))-set(chr(v)for v in table)
    sheet=Image.new('RGB',(2048,2048),'#24282c')
    pen=ImageDraw.Draw(sheet)
    def word(q,x,y,s,ink,roman=False):
        face=ImageFont.truetype(str(font/('BarlowCondensed-SemiBold.ttf'if roman else 'NotoMedium.ttf')),s)
        pen.text((x,y),q,ink,font=face,anchor='mm',stroke_width=0)
    for i,(jp,en) in enumerate(alltext):
        x=i%4*512;y=i//4*128
        bg=('#08623f'if i not in (15,16,17,18,23)else '#efb014')if i<24 else colors[(i-24)%16]
        rgb=tuple(bytes.fromhex(bg[1:]))
        light=sum(rgb)/3>158 or i in (15,16,17,18,23)
        ink=('#17191f' if i<24 else '#153466') if light else '#f7f8f2'
        pen.rectangle((x,y,x+511,y+127),fill=bg)
        if i<24:
            pen.rounded_rectangle((x+7,y+6,x+504,y+121),9,outline=ink,width=3)
            word(' '.join(jp) if len(jp)<5 else jp,x+256,y+42,54,ink)
            word(en,x+256,y+94,34,ink,True)
        else:
            if i%4==0:
                word(en,x+256,y+61,71,ink,True)
            elif i%4==1:
                word(jp,x+256,y+55,74,ink)
                pen.rectangle((x+51,y+105,x+461,y+111),fill=ink)
            else:
                word(jp,x+256,y+43,61,ink)
                word('   '.join(en.split(' ')),x+256,y+96,30,ink,True)
    for i,(jp,en) in enumerate(brands[:16]):
        x=i*128;y=1536
        bg=colors[i]
        pen.rectangle((x,y,x+127,y+511),fill=bg)
        for k,letter in enumerate(jp):
            ink='#184072'if sum(bytes.fromhex(bg[1:]))>500 else '#ebf0e6'
            word(letter,x+64,y+251+int((k-(len(jp)-1)*.5)*424/len(jp)),min(92,426//len(jp)),ink)
    sheet.save(root/'Surface/CityLetters.png',compress_level=8)
