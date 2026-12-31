using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using System.Threading;

namespace LoomOffline {
    sealed class ActionFile {
        internal string path,before,after,source;
        internal Item item;
        internal string Line(){return path+"\t"+before+"\t"+after;}
    }
    sealed partial class Setup {
        string StateRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoomAtlas","Backups",KeyOf(home).Substring(0,16));}}
        string rootWork;
        sealed class SourceLock:IDisposable {
            readonly Mutex gate;
            internal SourceLock(string id){
                gate=new Mutex(false,@"Local\LoomAtlas-Setup-"+id);
                try{
                    if(!gate.WaitOne(0)){gate.Dispose();throw new Issue("BUSY","另一份织途安装程序正在工作。请等它完成。");}
                }catch(AbandonedMutexException){}
            }
            public void Dispose(){gate.ReleaseMutex();gate.Dispose();}
        }
        List<string> Receipts(){
            NoLinks(StateRoot);
            if(!Directory.Exists(StateRoot))return new List<string>();
            var dirs=Directory.GetDirectories(StateRoot).Where(d=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d),@"^[0-9]{17}_[a-f0-9]{8}$")).OrderByDescending(x=>x).ToList();
            foreach(string d in dirs)NoLinks(d);
            return dirs.Where(d=>File.Exists(Path.Combine(d,"changes.tsv"))&&!File.Exists(Path.Combine(d,"reverted"))).ToList();
        }
        static void Durable(string path,string text){
            byte[] data=Utf.GetBytes(text);
            using(var s=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){
                s.Write(data,0,data.Length);s.Flush(true);
            }
        }
        static void Seal(string folder,string marker,string value){
            string dest=Path.Combine(folder,marker);
            if(File.Exists(dest))return;
            string part=Path.Combine(folder,"mark_"+Guid.NewGuid().ToString("N")+".tmp");
            Durable(part,value);File.Move(part,dest);
        }
        string BackupFile(string folder,string relative){return PathAt(folder,"before/"+relative);}
        static string CreateId(){
            return DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N").Substring(0,8);
        }
        bool ValidBackupPath(string rel,string a,string b){
            Item e;
            if(contents.TryGetValue(rel,out e) && e.path==rel){
                if(e.Old)return false;
                if(e.Primary)return b==Separator || b==e.hash;
                return a==Separator && b==e.hash;
            }
            return PossibleOld(rel) && (a==Separator||b==Separator);
        }
        List<ActionFile> ReadReceipt(string folder){
            string file=PathAt(folder,"changes.tsv");NoLinks(file);
            var lines=File.ReadAllLines(file,Utf);
            Require(lines.Length>1 && lines[0]==Bundle.Catalog+"\t"+KeyOf(home),"BACKUP_MISMATCH","最近的备份来自不同目录或另一个版本。请使用相应安装包还原。\n"+folder);
            var seen=new HashSet<string>(CI);
            var records=new List<ActionFile>();
            foreach(var line in lines.Skip(1)){
                var f=line.Split('\t');
                Require(f.Length==3 && seen.Add(f[0]) && f[1]!=f[2] && f.Skip(1).All(s=>s==Separator||DigestPattern.IsMatch(s)) &&
                    ValidBackupPath(f[0],f[1],f[2]),"INVALID_BACKUP","备份清单不完整或超出本次可还原的文件范围。");
                FileAt(f[0]);
                records.Add(new ActionFile{path=f[0],before=f[1],after=f[2],source=BackupFile(folder,f[0])});
            }
            return records;
        }
        void EnsureReady(){
            foreach(var folder in Receipts())if(!File.Exists(Path.Combine(folder,"complete"))||File.Exists(Path.Combine(folder,"reverting"))){
                info["backup"]=folder;
                throw new Issue("RECOVERY_REQUIRED","发现一次中断的更新。请先用原安装包运行 --rollback 恢复，再重试。");
            }
        }
        void CheckSpace(IEnumerable<ActionFile> plan){
            long keep=0,add=0,max=0;
            foreach(var e in plan){
                long old=e.before==Separator?0:new FileInfo(FileAt(e.path)).Length;
                long next=e.item==null?(e.source==null?0:new FileInfo(e.source).Length):e.item.size;
                keep+=old;add+=Math.Max(0,next-old);max=Math.Max(max,next);
                if(old>0)Require((File.GetAttributes(FileAt(e.path))&FileAttributes.ReadOnly)==0,"READ_ONLY","目标文件只读，已停止。\n"+e.path);
            }
            var game=new DriveInfo(Path.GetPathRoot(home));
            var save=new DriveInfo(Path.GetPathRoot(StateRoot));
            const long buffer=6*1024*1024;
            info["gameBytesNeeded"]=add+max;info["backupBytesNeeded"]=keep;
            Require(game.AvailableFreeSpace>add+max+buffer+(Eq(game.Name,save.Name)?keep:0) && save.AvailableFreeSpace>keep+buffer,
                 "NO_SPACE","游戏盘或本地备份盘的可用空间不足，请先清理空间。");
        }
        void StageBefore(List<ActionFile> plan){
            Require(!Under(StateRoot,home),"BAD_PATH","备份目录必须位于游戏之外。");
            CheckSpace(plan);
            rootWork=Path.Combine(StateRoot,CreateId());
            EnsureDir(rootWork);
            int i=0;
            var list=new StringBuilder(Bundle.Catalog+"\t"+KeyOf(home)+"\n");
            foreach(var f in plan){
                if((i++%64)==0)Notice(35+10*i/plan.Count,"备份既有文件  "+i+" / "+plan.Count);
                Require(ValidBackupPath(f.path,f.before,f.after),"BAD_PATH","未授权的写入目标。\n"+f.path);
                if(f.before!=Separator){
                    string dest=BackupFile(rootWork,f.path);
                    EnsureDir(Path.GetDirectoryName(dest));NoLinks(dest);
                    File.Copy(FileAt(f.path),dest,false);
                    Require(Hash(dest)==f.before,"CHANGED","备份时内容发生变化，请退出其他管理器再重试。\n"+f.path);
                }
                list.Append(f.Line()).Append('\n');
            }
            string stage=Path.Combine(rootWork,"changes.tmp");
            Durable(stage,list.ToString());
            File.Move(stage,Path.Combine(rootWork,"changes.tsv"));
            info["backup"]=rootWork;
        }
        static void Put(string dest,string fromHash,string toHash,Func<Stream> source){
            if(fromHash==toHash)return;
            Require(DiskHash(dest)==fromHash,"CHANGED","文件在检查后被更改，未覆盖该文件。\n"+dest);
            if(toHash==Separator){
                // Only files saved to this transaction or created by it reach this branch.
                Require(fromHash!=Separator,"CHANGED","没有待移除的文件。");
                File.Delete(dest);return;
            }
            string folder=Path.GetDirectoryName(dest);EnsureDir(folder);
            string tmp=Path.Combine(folder,".loom-"+Guid.NewGuid().ToString("N")+".tmp");
            bool made=false;
            try{
                using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072)){
                    made=true;
                    using(var input=source())input.CopyTo(output,131072);
                }
                Require(Hash(tmp)==toHash,"BAD_COPY","写入校验失败。\n"+dest);
                Require(DiskHash(dest)==fromHash,"CHANGED","文件在操作时被改动，已停止。\n"+dest);
                if(fromHash==Separator)File.Move(tmp,dest);
                else File.Replace(tmp,dest,null);
                made=false;
            }finally{if(made && File.Exists(tmp))File.Delete(tmp);}
        }
        static int Order(ActionFile x){
            if(x.path==Mod)return x.after==Separator?-5:5;
            if(x.path=="winhttp.dll")return -2;
            if(PossibleOld(x.path))return x.after==Separator?-4:4;
            return x.path==Guide?3:0;
        }
        void Restore(string folder,bool failure){
            info["backup"]=folder;MustBeClosed();
            var records=ReadReceipt(folder);
            bool completed=File.Exists(Path.Combine(folder,"complete")) && !File.Exists(Path.Combine(folder,"reverting"));
            var back=new List<ActionFile>();bool keepShared=false;
            if(records.Any(f=>f.path==Loader||f.path==Manager)){
                var newlyAdded=new HashSet<string>(records.Where(r=>r.before==Separator).Select(r=>r.path),CI);
                keepShared=Plugins(FileAt("BepInEx/plugins")).Any(p=>!newlyAdded.Contains(p.Substring(home.Length+1).Replace('\\','/'))) ||
                    Plugins(FileAt("BepInEx/patchers")).Any();
            }
            int i=0;
            foreach(var r in records.AsEnumerable().Reverse()){
                Item file;
                if(keepShared && contents.TryGetValue(r.path,out file) && !file.Primary)continue;
                if((i++%64)==0)Notice(4+36*i/records.Count,"检查还原条件  "+i+" / "+records.Count);
                string actual=DiskHash(FileAt(r.path));
                if(actual==r.before && (!completed || failure))continue;
                Require(actual==r.after,"CHANGED","安装后文件又有变化。为保护新内容，请先核实再恢复。\n"+r.path);
                if(r.before!=Separator)Require(DiskHash(r.source)==r.before,"INVALID_BACKUP","备份文件缺失或内容变动。\n"+r.path);
                back.Add(r);
            }
            MustBeClosed();
            Seal(folder,"reverting","1");
            i=0;
            foreach(var r in back){
                if((i++%64)==0){MustBeClosed();Notice(40+55*i/back.Count,"正在还原  "+i+" / "+back.Count);}
                Put(FileAt(r.path),r.after,r.before,()=>File.OpenRead(r.source));
                Require(DiskHash(FileAt(r.path))==r.before,"RESTORE_FAILED","还原校验失败。\n"+r.path);
            }
            Seal(folder,"reverted",DateTime.UtcNow.ToString("o"));
            info["changed"]=back.Count;info["retainedShared"]=keepShared;
        }
        void Rollback(){
            var recent=Receipts();
            Require(recent.Count>0,"NO_BACKUP","这个目录没有可回退的安装记录。");
            Restore(recent.First(),false);
            Done("ROLLED_BACK","本次改动已还原并校验。"+((bool)info["retainedShared"]?"其他插件仍在使用前置，保留了共享组件。":""));
        }
        void Apply(List<ActionFile> changes,Media media,string action){
            var plan=changes.OrderBy(Order).ThenBy(f=>f.path,StringComparer.Ordinal).ToList();
            Require(plan.Count>0 && plan.Select(x=>x.path).Distinct(CI).Count()==plan.Count,"PLAN_ERROR","安装清单重复或为空。");
            MustBeClosed();StageBefore(plan);
            try{
                MustBeClosed();
                int i=0;
                foreach(var f in plan){
                    if((i++%64)==0 || f.path==Mod){
                        MustBeClosed();Notice(46+33*i/plan.Count,(action=="install"?"正在安装  ":"正在卸载  ")+i+" / "+plan.Count);
                    }
                    Put(FileAt(f.path),f.before,f.after,()=>f.item!=null?media.Open(f.item):File.OpenRead(f.source));
                }
                i=0;
                foreach(var x in plan){
                    if((i++%96)==0)Notice(79+17*i/plan.Count,"复核落盘文件  "+i+" / "+plan.Count);
                    Require(DiskHash(FileAt(x.path))==x.after,"BAD_COPY","安装后的文件校验失败。\n"+x.path);
                }
                if(action=="install")using(var s=File.OpenRead(FileAt(Guide)))CheckLinks(s);
                info["changed"]=plan.Count;
                Seal(rootWork,"complete",action);
            }catch(Exception error){
                try{
                    Restore(rootWork,true);
                    info["rolledBack"]=true;
                }catch(Exception recovery){
                    throw new Issue("RECOVERY_REQUIRED","操作中断。为保护文件未继续覆盖。请退出游戏，使用 --rollback 恢复。\n"+error.GetType().Name+"\n"+recovery.GetType().Name+"\n"+rootWork);
                }
                throw new Issue("FAILED_REVERTED","安装未完成，已还原并核验此次改动。\n"+error.GetType().Name);
            }
        }
        List<ActionFile> Compare(bool uninstall){
            var plan=new List<ActionFile>();
            int kept=0,missing=0,changed=0,i=0;
            var list=contents.Values.Where(e=>e.Primary || (!uninstall && ((wantLoader&&e.group=="loader")||(wantManager&&e.group=="manager")))).ToList();
            var examples=new List<string>();
            var folders=new Dictionary<string,bool>(CI);
            foreach(var e in list){
                if((i++%96)==0)Notice(7+20*i/list.Count,"核对已安装文件  "+i+" / "+list.Count);
                var dest=FileAt(e.path);
                string dir=Path.GetDirectoryName(dest);
                if(!folders.ContainsKey(dir)){
                    NoLinks(dir);folders.Add(dir,Directory.Exists(dir));
                }
                string old=Separator;
                if(folders[dir]){
                    if(File.Exists(dest)){
                        Require((File.GetAttributes(dest)&FileAttributes.ReparsePoint)==0,"LINK","目标为链接，未跟随。\n"+e.path);
                        old=Hash(dest);
                    }else Require(!Directory.Exists(dest),"CONFLICT","同名目录占用文件位置。\n"+e.path);
                }
                if(uninstall){
                    if(old==Separator)continue;
                    Require(old==e.hash,"CHANGED","这份织途已经更新或文件有改动，未卸载。请使用实际安装的版本核对。\n"+e.path);
                    plan.Add(new ActionFile{path=e.path,before=old,after=Separator});continue;
                }
                if(old==e.hash){kept++;continue;}
                if(old==Separator)missing++;else changed++;
                Require(e.Primary || old==Separator,"CONFLICT","已有前置组件与离线包不同，已停止。\n"+e.path);
                plan.Add(new ActionFile{path=e.path,item=e,before=old,after=e.hash});
                if(examples.Count<6)examples.Add(e.path);
            }
            if(!uninstall){
                info["unchanged"]=kept;info["missing"]=missing;info["different"]=changed;
                if(examples.Count>0)info["examples"]=examples;
                foreach(string rel in oldMaps)plan.Add(new ActionFile{path=rel,before=DiskHash(FileAt(rel)),after=Separator});
            }
            return plan;
        }
        void Uninstall(){
            MustBeClosed();EnsureReady();
            var plan=Compare(true);
            if(plan.Count==0){Done("ABSENT","未发现此版本的织途文件。");return;}
            var added=new HashSet<string>(CI);
            foreach(var folder in Receipts()){
                // A previous version might have its own installation journal.
                var path=Path.Combine(folder,"changes.tsv");
                if(!File.ReadLines(path).First().StartsWith(Bundle.Catalog+"\t",StringComparison.Ordinal))continue;
                foreach(var entry in ReadReceipt(folder)){
                    if(!PossibleOld(entry.path)||!added.Add(entry.path)||entry.after!=Separator)continue;
                    string now=DiskHash(FileAt(entry.path));
                    if(now==entry.before)continue;
                    Require(now==Separator && DiskHash(entry.source)==entry.before,"CHANGED","旧地图备份或目标已变化，无法在卸载时安全还原。\n"+entry.path);
                    plan.Add(new ActionFile{path=entry.path,before=Separator,after=entry.before,source=entry.source});
                }
            }
            Apply(plan,null,"uninstall");
            Done("UNINSTALLED","已卸载这份织途，保留前置、存档、个人设置、轨迹和其他插件。");
        }
    }
}
