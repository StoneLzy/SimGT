"""Render the inspection film from the soundfilm player's matched frames."""
from pathlib import Path
import subprocess as sp,sys,tempfile
from PIL import Image,ImageDraw,ImageFont

root=Path(__file__).resolve().parents[2]
src=Path(sys.argv[1])
dest=root/'Docs/Media'
scale=3
segments=[
    ('BoreEntry',390,'TOKYO  /  CHASE','东京 · 入隧道','桥面、侧墙与隧道的回声'),
    ('BoreExit',360,'TOKYO  /  COCKPIT','东京 · 出隧道','驾驶舱里的尾音变化'),
    ('Kerb',330,'BRANDS HATCH  /  CHASE','布兰兹哈奇 · 右侧路肩','听右轮越过接缝的节奏'),
    ('CockpitRain',360,'FUJI  /  COCKPIT','富士 · 暴雨','雨点、雨刷和轮胎排水'),
    ('Pass',300,'TSUKUBA  /  TRACKSIDE','筑波 · 路边机位','车群经过镜头时的音调变化'),
]
def plate(i,caption,title,desc,path):
    fontdir=Path('/System/Library/Fonts')
    def font(size,w=0,latin=False):
        file='Avenir Next.ttc' if latin else 'Hiragino Sans GB.ttc'
        return ImageFont.truetype(str(fontdir/file),size*scale,index=w)
    width,height=417,122
    layer=Image.new('RGBA',(width*scale,height*scale))
    draw=ImageDraw.Draw(layer)
    def coords(*values):return tuple(int(scale*x) for x in values)
    draw.rounded_rectangle(coords(1,1,401,117),radius=15*scale,fill=(9,19,32,212),
                           outline=(220,238,255,52),width=scale)
    draw.rounded_rectangle(coords(19,21,43,24),radius=scale,fill='#8cf0e5')
    draw.text(coords(53,22),caption,font=font(13,2,True),anchor='lm',fill='#9ce6ea')
    draw.text(coords(377,22),'0%d  /  05'%i,font=font(13,5,True),anchor='rm',fill='#a9bdcc')
    draw.text(coords(18,56),title,font=font(24,2),anchor='lm',fill='white')
    draw.text(coords(19,89),desc,font=font(17),anchor='lm',fill='#d0dfe9')
    layer.resize((width,height),Image.Resampling.LANCZOS).save(path)
def run(*args):sp.run(['ffmpeg','-loglevel','error','-nostdin','-y',*map(str,args)],check=True)
with tempfile.TemporaryDirectory(dir=root/'.work',prefix='soundclip-') as folder:
    work=Path(folder)
    parts=[];tracks=[]
    for j,(name,n,legend,title,desc) in enumerate(segments):
        file=work/(name+'.png')
        plate(j+1,legend,title,desc,file)
        length=n/60
        assert len(list((src/name).glob('*.jpg')))==n
        wav=src/(name+'.wav')
        assert wav.stat().st_size==44+800*4*n
        tracks+=['-i',wav]
        part=work/(name+'.mp4')
        print('encoding',name,flush=True)
        filters=('[0:v]scale=out_color_matrix=bt709:out_range=tv,format=yuv420p[v];'
                 '[1:v]format=rgba,fade=in:st=0.08:d=.17:alpha=1,fade=out:st=3.6:d=.27:alpha=1[l];'
                 '[v][l]overlay=x=48:y=736:shortest=1:format=yuv420[out]').replace('d=.','d=0.')
        run('-threads',2,'-framerate',60,'-i',src/name/'%05d.jpg','-loop',1,'-framerate',60,'-i',file,
            '-filter_complex',filters,'-map','[out]','-frames:v',n,'-an','-c:v','libx264','-threads',4,
            '-preset','fast','-crf',18,'-maxrate','17M','-bufsize','18M','-colorspace','bt709',
            '-color_primaries','bt709','-color_trc','bt709',part)
        parts.append('file '+str(part))
    (work/'parts.txt').write_text('\n'.join(parts))
    sound=[]
    for i,(_,frames,*_) in enumerate(segments):
        sound.append(f'[{i+1}:a]afade=in:d=0.062,afade=out:st={frames/60-.074}:d=0.074[a{i}]')
    sound.append(''.join(f'[a{i}]' for i in range(len(parts)))+f'concat=n={len(parts)}:v=0:a=1[mix]')
    run('-f','concat','-safe',0,'-i',work/'parts.txt',*tracks,'-filter_complex',';'.join(sound),'-map','0:v',
        '-map','[mix]','-c:v','copy','-c:a','aac','-b:a','256k','-movflags','+faststart',work/'CircuitSound.mp4')
    (work/'CircuitSound.mp4').replace(dest/'CircuitSound.mp4')
