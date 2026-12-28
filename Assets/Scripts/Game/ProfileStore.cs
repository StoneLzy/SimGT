using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace SimGT
{
    // Keep recovery state outside the serialised driver. A failed purchase
    // can replace the in-memory Pilot, but must never lift a write block.
    internal sealed class ProfileStore
    {
        readonly string path,seed;
        bool recovered,loaded;
        internal bool ReadOnly {get;private set;}
        internal string Message {get;private set;}
        internal ProfileStore(string path,string seed=null){this.path=path;this.seed=seed;}

        // Publish a complete snapshot on first launch. On an I/O failure
        // Read() stays read-only and the next launch can retry the import.
        // Never copy the gallery, write to the source or overwrite beta saves.
        void PrepareDirectory(){
            string target=Path.GetDirectoryName(path);
            if(Directory.Exists(target))return;
            if(seed==null||!Directory.Exists(seed)){Directory.CreateDirectory(target);return;}
            string staging=target+".import-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(staging);
            try{
                foreach(string entry in Directory.EnumerateFiles(seed)){
                    string name=Path.GetFileName(entry);
                    if(name!="Driver.json"&&name!="Driver.json.previous"&&name!="Driver.json.pending"&&
                       !(name.StartsWith("Ghost-",StringComparison.Ordinal)&&name.EndsWith(".lap",StringComparison.Ordinal)))continue;
                    if((File.GetAttributes(entry)&FileAttributes.ReparsePoint)!=0)continue;
                    File.Copy(entry,Path.Combine(staging,name));
                }
                Directory.Move(staging,target);
            }finally{
                if(Directory.Exists(staging))Directory.Delete(staging,true);
            }
        }

        static Pilot NewDriver(){
            var fresh=new Pilot();fresh.Validate();return fresh;
        }

        internal Pilot Read(){
            loaded=recovered=ReadOnly=false;Message=null;
            try{
                PrepareDirectory();
                bool damaged=false;
                // A committed previous save wins over an uncommitted write.
                foreach(var file in new[]{path,path+".previous",path+".pending"}){
                    string data;
                    try{data=File.ReadAllText(file,Encoding.UTF8).Trim();}
                    catch(FileNotFoundException){continue;}
                    try{
                        // JsonUtility accepts {} as a new profile. It is not
                        // a usable snapshot of a driver's actual collection.
                        if(data.Length<3||data[0]!='{'||data[data.Length-1]!='}'||
                           !data.Contains("\"car\"")||
                           !(data.Contains("\"garage\"")||data.Contains("\"credits\"")||data.Contains("\"version\"")))
                            throw new InvalidDataException("Incomplete driver record");
                        var p=JsonUtility.FromJson<Pilot>(data);
                        if(p==null)throw new InvalidDataException("Empty driver record");
                        if(p.version>Pilot.CurrentVersion){
                            ReadOnly=true;
                            Message="存档来自更高版本，已暂停保存。请使用新版打开。";
                            return NewDriver();
                        }
                        int revision=p.version;
                        p.Validate();
                        if(revision<Pilot.CurrentVersion){
                            var archive=path+".v"+revision;
                            if(!File.Exists(archive)){
                                try{File.Copy(file,archive);}
                                catch(Exception err){Debug.LogWarning("Could not archive previous profile: "+err.Message);}
                            }
                        }
                        recovered=file!=path;
                        if(recovered)Message="已从备份恢复车手资料，请核对车库与赛事进度。";
                        loaded=true;
                        return p;
                    }catch(Exception e) when (e is ArgumentException||e is InvalidDataException||
                        e is NullReferenceException||e is IndexOutOfRangeException||e is OverflowException){
                        damaged=true;
                        Debug.LogWarning("Unreadable driver record "+Path.GetFileName(file)+": "+e.Message);
                    }
                }
                if(!damaged){loaded=true;return NewDriver();}
            }catch(Exception e){
                Debug.LogWarning("Cannot open driver storage: "+e.Message);
            }
            ReadOnly=true;
            Message="无法读取本地存档，本次不保存进度。原文件已保留。";
            return NewDriver();
        }

        internal bool Write(Pilot p){
            if(ReadOnly||!loaded||p==null)return false;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // A pending file can be the only good copy after an interrupted
                // first write. Never truncate it while recovering that state.
                string tmp=path+(recovered?".recovery":".pending");
                // The garage persists every selection. Keep the atomic
                // commit and disk flush, skip whitespace in the snapshot.
                byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(p));
                using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
                    stream.Write(bytes,0,bytes.Length);stream.Flush(true);
                }
                if(!recovered)Pilot.Commit(tmp,path);
                else if(!File.Exists(path))File.Move(tmp,path);
                else{
                    // Rotate a corrupt main file separately so an interrupted
                    // recovery cannot replace the only known good backup.
                    string damaged=path+".damaged";
                    if(File.Exists(damaged))damaged+="."+Guid.NewGuid().ToString("N");
                    File.Replace(tmp,path,damaged);
                }
                recovered=false;Message=null;
                return true;
            }catch(Exception e){
                Debug.LogWarning("Driver save: "+e.Message);
                return false;
            }
        }
    }
}
