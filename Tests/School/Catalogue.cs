using System;
using System.Globalization;
using System.IO;
using System.Linq;
using SimGT;
using static SimGT.DrivingSchool;

static partial class SchoolProbe
{
    // Emit the actual player catalogue, never a separately maintained UI
    // list. In particular, use the loan tyre override in master challenges.
    static void Catalogue(string file)
    {
        string Text(object value)=>"\""+Convert.ToString(value,CultureInfo.InvariantCulture).Replace("\"","\"\"")+"\"";
        using var rows=new StreamWriter(file,false,new System.Text.UTF8Encoding(true));
        rows.WriteLine("id,code,book,grade,subject,skill,advice,car,drive,tyre,track,weather,time,start_m,finish_m,distance_m,start_kmh,stop_box_m,gates_m,gold_s,silver_s,bronze_s,bronze_car,gold_car");
        string ModelName(int i)=>Model.All[i].make+" "+Model.All[i].name;
        for(int i=0;i<Count;i++){
            int stage=i/PerStage;
            var exercise=Lessons[i];var goals=Marks[i];var tyre=Compound.All[(int)exercise.Rubber];
            var values=new object[]{
                i,Codes[stage]+(i%PerStage+1).ToString("00"),stage<PageStages?"标准":"大师",Grades[stage],exercise.title,
                exercise.focus,exercise.tip,ModelName(exercise.car),Model.All[exercise.car].drive,tyre.code+" "+tyre.name,
                Tracks.Code[exercise.course],exercise.sky,exercise.period,exercise.start,exercise.finish,
                exercise.Distance,exercise.kph,exercise.box,string.Join(" ",exercise.gates),goals.gold,goals.silver,goals.bronze,
                ModelName(SchoolBook.Gift(stage,false)),ModelName(SchoolBook.Gift(stage,true))
            };
            rows.WriteLine(string.Join(",",values.Select(Text)));
        }
        Console.WriteLine($"Wrote {Count} lessons to {file}.");
    }
}
