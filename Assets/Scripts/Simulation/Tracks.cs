using System;
namespace SimGT
{
    // Venue numbers are persistent identifiers in records, ghost files and
    // championships. Append a new circuit without reordering a saved one.
    public static class Tracks
    {
        public const int Count=16;
        public static bool Eifel(int course)=>course>=13&&course<=15;
        public static readonly string[] Code={"TC","LS","SZ","FJ","BH","MN","SP","RB","IM","YM","TK","PI","DY","NN","NG","NE"};
        public static readonly string[] Asset={"Tsukuba","Laguna","Suzuka","Fuji","Brands","Monza","Spa","Spielberg","Imola","Marina","Shiodome","Island","Speedway","Eifel","Eifel","Eifel"};
        public static readonly string[] Venues={"Tsukuba Circuit","Laguna Seca","Suzuka Circuit","Fuji Speedway","Brands Hatch GP","Monza","Spa-Francorchamps","Red Bull Ring","Imola","Yas Marina Circuit","Tokyo  /  Shiodome","Phillip Island GP","Daytona Tri-Oval","Nordschleife","Nürburgring GP","Nürburgring 24h"};
        public static readonly string[] Nations={"JP","US","JP","JP","GB","IT","BE","AT","IT","AE","JP","AU","US","DE","DE","DE"};
        public static readonly int[] Metres={2045,3602,5807,4563,3916,5793,7004,4326,4909,5281,6784,4450,4023,20832,5148,25378};
        // Bound reference recordings by distance. A full combined lap in
        // a small road car can exceed the old nine-minute file budget.
        public static int LapWindow(int length)=>Math.Max(540,length/8+60);
        public static bool Japan(int course)=>course==0||course==2||course==3||course==10;
        public static bool Temperate(int course)=>course>=0&&course!=1;
        public static int LightSite(int course)=>course==1?1:0;
        // Slot 0..119 remains the compact table shipped with 1.6.
        // Extra keys pack three stable IDs plus time into a sparse table.
        public const int RecordCount=120;
        public static int RecordIndex(int car,int venue,Sky sky,DayPart part=DayPart.Noon){
            sky=Weather.Canonical(sky,part);
            part=Weather.ClockFor(sky,part);
            if(car<6&&venue<4&&(int)sky<5&&(part==DayPart.Noon||sky==Sky.Sunset)){
                if(venue<2)return (int)sky<3?car*6+venue*3+(int)sky:36+((int)sky-3)*12+car*2+venue;
                return 60+((venue-2)*6+car)*5+(int)sky;
            }
            return RecordCount+(car<<16)+(venue<<8)+((int)sky<<4)+(int)part;
        }
    }
}