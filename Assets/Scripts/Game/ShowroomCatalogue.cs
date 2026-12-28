using System;
using System.Collections.Generic;

namespace SimGT
{
    // Entries retain original model IDs. A change of shelf never changes
    // the VIN, the player's garage setup or a car's price / stock PP.
    internal sealed class StockShelf
    {
        public readonly string title, subtitle, country;
        public readonly int[] cars;
        public readonly int region;
        public readonly int featured;
        public readonly bool byClass;
        public StockShelf(string title,string subtitle,string country,int region,
            bool byClass,Predicate<Model> includes,string hero=null){
            this.title=title;this.subtitle=subtitle;this.country=country;
            this.region=region;this.byClass=byClass;
            var list=new List<int>();
            int pick=-1;
            for(int i=0;i<Model.All.Length;i++){
                var model=Model.All[i];
                if(!includes(model))continue;
                list.Add(i);
                if(model.file==hero)pick=i;
            }
            cars=list.ToArray();
            if(cars.Length==0)throw new InvalidOperationException("Empty dealer shelf "+title);
            featured=pick>=0?pick:cars[0];
        }
        public bool Includes(int id)=>Array.IndexOf(cars,id)>=0;
        public int Next(int id,int delta){
            int i=Array.IndexOf(cars,id);
            return cars[((i+delta)%cars.Length+cars.Length)%cars.Length];
        }
    }
    internal static class ShowroomCatalogue
    {
        public static readonly string[] regions={"亚洲","欧洲","美洲"};
        public static readonly string[] zone={"ASIA","EUROPE","AMERICAS"};
        public static readonly StockShelf all=new StockShelf("全部车型","ALL MODELS","",-1,false,m=>true,"R35");
        public static readonly StockShelf[][] brands=BuildBrands();
        static StockShelf[][] BuildBrands(){
            // Use the marque's origin, not the country where an individual
            // factory is located or the current parent company's address.
            var local=new (string make,string name,string code,int region,string featured)[]{
                ("EUNOS","日本","JP",0,null),("HONDA","日本","JP",0,"NSX"),
                ("LEXUS","日本","JP",0,"LC500"),
                ("MAZDA","日本","JP",0,"FD"),("NISSAN","日本","JP",0,"R34"),
                ("SUZUKI","日本","JP",0,null),("TOYOTA","日本","JP",0,"Trueno"),
                ("ABARTH","意大利","IT",1,null),("AUDI","德国","DE",1,"R8"),
                ("AUSTIN","英国","GB",1,null),("BMW","德国","DE",1,"E30"),
                ("FERRARI","意大利","IT",1,null),("FIAT","意大利","IT",1,null),
                ("LAMBORGHINI","意大利","IT",1,null),("LOTUS","英国","GB",1,null),
                ("MASERATI","意大利","IT",1,"MaseratiGT3"),
                ("MERCEDES-AMG","德国","DE",1,"AMGGT"),
                ("PORSCHE","德国","DE",1,"Carrera"),("VOLKSWAGEN","德国","DE",1,"Bug"),
                ("CHEVROLET","美国","US",2,"Stingray"),("FORD","美国","US",2,"MustangGT3")
            };
            var shelves=new StockShelf[regions.Length][];
            var membership=new int[Model.All.Length];
            for(int i=0;i<shelves.Length;i++){
                var list=new List<StockShelf>();
                var makes=new HashSet<string>(StringComparer.Ordinal);
                foreach(var b in local){
                    if(b.region!=i)continue;
                    makes.Add(b.make);
                    var entry=new StockShelf(b.make,b.name,b.code,i,false,m=>m.make==b.make,b.featured);
                    foreach(int id in entry.cars)membership[id]++;
                    list.Add(entry);
                }
                list.Insert(0,new StockShelf(regions[i]+"品牌",zone[i],"",i,false,
                    m=>makes.Contains(m.make),i==0?"R35":i==1?"GT1":"Mustang"));
                shelves[i]=list.ToArray();
            }
            for(int i=0;i<membership.Length;i++)if(membership[i]!=1)
                throw new InvalidOperationException("Please assign exactly one dealer to "+Model.All[i].file);
            return shelves;
        }
        public static int RegionOf(int model){
            for(int i=0;i<brands.Length;i++)if(brands[i][0].Includes(model))return i;
            return 0;
        }
        // Classic is also a period filter. An AE86 is both a classic
        // and a performance car, just as a 911 Turbo can be a classic sports car.
        static bool Touring(Model m)=>m.file is "Fit" or "City" or "Swift" or "Uno" or "Golf" or "Corolla" or "Bug" or "Cooper" or "Yaris";
        static bool Racing(Model m)=>m.Competition||m.file=="FordGT";
        static bool Performance(Model m)=>m.file is "Trueno" or "Civic" or "E30" or "E36" or "Kenmeri" or "Quattro" or "Abarth" or "Hako" or "Mustang" or "R34" or "Altezza" or "GRYaris" or "M3Comp";
        public static readonly StockShelf[] classes={
            all,
            new StockShelf("家用车","EVERYDAY","",-1,true,Touring,"Fit"),
            new StockShelf("经典车","CLASSICS","",-1,true,m=>m.year<2000,"Bug"),
            new StockShelf("性能车","PERFORMANCE","",-1,true,Performance,"R34"),
            new StockShelf("跑车","SPORTS CARS","",-1,true,m=>!Touring(m)&&!Performance(m)&&!Racing(m),"Ferrari"),
            new StockShelf("赛车","RACING","",-1,true,Racing,"Hybrid")
        };
    }
}
