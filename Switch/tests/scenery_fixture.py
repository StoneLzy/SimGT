"""Mac-only offscreen fixed camera audit, reuses native RoadGrain test path.

No Switch or user profile. Temporary test-only source copy; source and NRO
are never modified by fixture. Compare installed original desktop's
TokyoFlankChecks camera positions with the actual shared NX renderer.
"""
from pathlib import Path
import os,sys,tempfile,shutil,subprocess,socket,csv,contextlib,io,tarfile
R=Path(__file__).resolve().parents[2];sys.path.insert(0,str(R/"Switch/tools"))
import live
from PIL import Image
import numpy as np
# (venue, station, yaw, km/h, survey-style camera)
cases=[
    (10,0,0,0,False),(10,76,0,30,False),(0,2039,0,30,False),(3,301,0,30,False),
    (10,154,0,90,False),(10,314,0,120,False),(10,4445,0,130,False),(10,4480,0,130,False),(10,4804,0,130,False),(10,5175,0,130,False),
    (10,5200,0,0,True),(10,5290,0,0,True),(10,5358,0,0,True),(10,5716,57,0,True),
    (10,5854,0,0,True),(10,5905,94,0,True),(10,6200,0,0,True),
]
sdk="/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk"
def replace(f,a,b):
    s=f.read_text();assert s.count(a)==1,(f,a,s.count(a));f.write_text(s.replace(a,b))
def main(output,pack,style):
    output=Path(output);output.mkdir(parents=True,exist_ok=True)
    # reuse the exact compiled renderer in a diagnostic copy
    with tempfile.TemporaryDirectory(prefix="scenery-view-",dir=R/".work/nx") as tmp:
        d=Path(tmp);(d/"Switch").mkdir()
        if style in ("shadow","camera"):
            # Original baseline fixture stays reproducible even after camera
            # and materials have been corrected in the working tree.
            raw=subprocess.check_output(["git","-C",str(R),"archive","66072a7","Switch/drive"])
            with tarfile.open(fileobj=io.BytesIO(raw)) as tar:tar.extractall(d)
        else:
            shutil.copytree(R/"Switch/drive",d/"Switch/drive",ignore=shutil.ignore_patterns("bin","obj"))
        (d/"Switch/tests").symlink_to(R/"Switch/tests",target_is_directory=True)
        (d/"Assets").symlink_to(R/"Assets",target_is_directory=True)
        C=d/"Switch/drive";out=d/"out";out.mkdir()
        (out/"circuits.pack").symlink_to(Path(pack).resolve())
        f=C/"Drive.cs"
        s=f.read_text();a=s.index("                if(launch==10&&scratch");b=s.index("                bool schoolFrame",a)
        seq=",".join("("+str(v)+","+str(st)+","+str(yaw)+","+str(kmh)+","+str(survey).lower()+")" for v,st,yaw,kmh,survey in cases)
        s=s[:a]+f'''
                if(launch==10&&scratch&&(int)axes[43] is >=1 and <={len(cases)}){{
                    var fixtures=new (int,int,int,int,bool)[]{{{seq}}};
                    var fixture=fixtures[(int)axes[43]-1];
                    int target=fixture.Item1; id=5; // original 4.4.2 TK test car (R35)
                    if(course!=target){{course=target;road=Course(target,true);}}
                    var conditions=new WeekendPlan{{course=target,sky=Sky.Day,period=DayPart.Noon}};
                    WeatherView.Prepare(target,Sky.Day,DayPart.Noon);
                    if(drive_school_free(target,(int)new Spec(Setup.Factory(id)).limit,0)==0)throw new InvalidOperationException("Scenery camera venue");
                    game=new Weekend(road,id,false,2,1,options:conditions);run=game.Run;
                    int station=fixture.Item2,yaw=fixture.Item3;
                    run.player.car.Reset(station,0,fixture.Item4/3.6f);game.samples[0].Capture(run.player,true);
                    game.Write(pose);pose[28]=pose[29]=pose[30]=pose[34]=pose[35]=0;
                    var lens=pose+Weekend.Size;
                    lens[0]=fixture.Item5?1:0;lens[1]=Model.All[id].BumperBias;
                    if(fixture.Item5){{
                        float off=yaw==0?0:2.2f;float h=yaw==94?2.5f:yaw==0?2.12f:1.22f;
                        var sample=road.At(station);var aim=road.At(station+(yaw==0?22:4));
                        var eye=sample.Point(off);var to=aim.Point(off);
                        lens[2]=eye.x;lens[3]=sample.Elevation(off)+h;lens[4]=eye.z;
                        lens[5]=to.x;lens[6]=aim.Elevation(off)+h;lens[7]=to.z;
                        lens[8]=yaw;lens[9]=yaw==0?2:-3;lens[10]=yaw==94?45:yaw==0?43:52;
                    }}
                    drive_frame(pose);continue;
                }}
''' + s[b:];s=s.replace("stackalloc float[Weekend.Size]","stackalloc float[Weekend.Size+11]")
        f.write_text(s)
        f=C/"renderer.cpp"
        projection=("    mat4 projection=perspective(radians(fov),16.f/9.f,.16f,680.f);" if style in ("shadow","camera") else "    mat4 projection=perspective(radians(fov),16.f/9.f,.16f,venue==10?4110.f:680.f);")
        replace(f,projection,''' 
    // Offscreen survey uses the exact desktop TokyoFlankChecks eye / yaw / FOV.
    const float *lens=p+grid::hud+32;
    if(bench.active()&&bench.test==live::RoadGrain&&lens[0]>0.5f){
        eye=make_vec3(lens+2);
        vec3 tangent=normalize(make_vec3(lens+5)-eye);
        tangent=vec3(rotate(mat4(1),radians(lens[8]),up)*vec4(tangent,0));
        vec3 across=normalize(cross(up,tangent));
        vec3 look=vec3(rotate(mat4(1),radians(lens[9]),across)*vec4(tangent,0));
        target=eye+look;fov=lens[10];camera=2;
    }
PROJECTION_PLACEHOLDER'''.replace("PROJECTION_PLACEHOLDER",projection))
        replace(f,"if(bench.shot==8)bench.advance=true;",f"if(bench.shot=={len(cases)*2})bench.advance=true;")
        if style=="shadow":
            # Both frames retain approved grain fix: difference only shadow term.
            replace(f,"#define NX_GRAIN_REFERENCE\\n","#define NX_SCENERY_SHADOW_REFERENCE\\n")
            h=C/"shaders.h";z=h.read_text();a=z.index('static const char *ground');b=z.index('float shade=visibility();',a)
            z=z[:b]+'''float shade=visibility();
#ifdef NX_SCENERY_SHADOW_REFERENCE
    shade=1.;
#endif
'''+z[b+len('float shade=visibility();'):];h.write_text(z)
        elif style=="camera":
            # A: original current NX chase; B: actual original PC default
            # chase formula, same car, physical pose, render and lighting.
            replace(f,"#define NX_GRAIN_REFERENCE\\n","#define NX_SCENERY_CAMERA_REFERENCE\\n")
            replace(f,"    const float *lens=p+grid::hud+32;","""    const float *lens=p+grid::hud+32;
    if(bench.active()&&bench.test==live::RoadGrain&&lens[0]<0.5f&&!inspectOldAsphalt){
        const float t=clamp((p[6]/3.6f-8.f)/62.f,0.f,1.f);
        const float velocity=t*t*(3.f-2.f*t);
        const float heading=p[3]-radians(p[31]);
        const vec3 dir(sinf(heading),0,cosf(heading));
        const vec3 forward=dir*cosf(p[33])+up*sinf(p[33]);
        const vec3 vertical=up*cosf(p[33])-dir*sinf(p[33]);
        const vec3 pivot(car.x,p[32],car.z);
        eye=pivot+forward*(-(6.13f+.226f*velocity)+lens[1])+vertical*1.94f;
        target=pivot+forward*3.046f+vertical*.637f+vec3(dir.z,0,-dir.x)*(.0075f*clamp(p[31],-16.f,16.f));
        fov=51.5f+5.241f*velocity;
    }""")
        else:
            replace(f,"#define NX_GRAIN_REFERENCE\\n","#define NX_SCENERY_SAME_REFERENCE\\n")
        env=dict(os.environ,PATH=sdk+":"+os.environ["PATH"],DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_NOLOGO="1")
        subprocess.run(["dotnet","build",str(C/"Drive.csproj"),"-c","Release","-p:NX=false","-o",str(out)],env=env,check=True,stdout=subprocess.DEVNULL)
        subprocess.run(["clang++","-std=c++17","-O2","-dynamiclib","-DNX_SCENERY_FIXTURE","-I"+str(R/".work/nx/mac/include"),"-I/opt/homebrew/include","-I/opt/homebrew/include/freetype2","-L/opt/homebrew/lib","-lfreetype","-lpng16","-lzstd","-lz","-framework","OpenGL","-framework","CoreFoundation","-framework","CoreGraphics","-framework","ImageIO",*[str(C/(n+".cpp")) for n in ("renderer","platform","audio","trace","lab","probes","journal")],"-o",str(out/"libsimdrive.dylib")],check=True)
        parent,child=socket.socketpair();parent.settimeout(40)
        env.update(NX_LAB="sg-roadgrain",NX_LAB_FD=str(child.fileno()),NX_FRAMES="2850",NX_CHECK_TYPE="1")
        with parent,child,subprocess.Popen(["dotnet",str(out/"SimGTNX.dll")],cwd=out,env=env,pass_fds=[child.fileno()]) as game:
            child.close()
            try:
                with parent.makefile("rb") as f,contextlib.redirect_stdout(io.StringIO()):
                    live.read_stream(f,out,"roadgrain",roadgrain_shots=2*len(cases))
                assert game.wait(timeout=40)==0
            finally:
                if game.poll() is None:game.kill()
        with (output/"fixtures.csv").open("w") as f:
            w=csv.writer(f);w.writerow(["file","venue","station","yaw","kmh","survey","variant","output","AA"])
            for i,fixture in enumerate(cases):
                for j in range(2):
                    p=out/f"roadgrain-{2*i+j+1}.png";name=f"{i+1:02d}-{style}-{j}.png"
                    with Image.open(p) as im:assert im.size==(1280,720) and np.array(im).std()>8
                    shutil.copyfile(p,output/name)
                    w.writerow([name,*fixture,j,"1280x720","ON"])
        shutil.copyfile(out/"screens.csv",output/"screens.csv")
    print(style,len(cases),"matched frozen pairs, native 540p with 720p capture, original road grain fix.")
if __name__=="__main__":main(sys.argv[1],sys.argv[2],sys.argv[3])
