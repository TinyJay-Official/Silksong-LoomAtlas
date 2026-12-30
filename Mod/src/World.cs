using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace Loom {
public sealed partial class Atlas {
    public readonly Dictionary<string,Form> forms=new Dictionary<string,Form>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> permit=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,bool> owned=new Dictionary<string,bool>();
    readonly Dictionary<string,Vector2> labels=new Dictionary<string,Vector2>();
    readonly HashSet<string> annotated=new HashSet<string>();
    readonly List<Form> pieces=new List<Form>();
    public RenderTexture canvas;
    readonly List<Form> extra=new List<Form>();
    GameMap native;
    Camera painter;
    bool pendingPaint;
    const float Width=9600,Height=4800;
    static readonly Dictionary<string,string> words=new Dictionary<string,string>{
        {"Bone","髓骨洞窟"},{"Bonetown","骸底镇"},{"Tut","苔藓洞穴"},{"Dock","深坞"},{"Ant","猎者小径"},{"Greymoor","灰沼"},{"Song","圣咏殿"},{"Crawl","沙噬虫道"},{"Clover","翠庭"},{"Belltown","钟心镇"},{"Shellwood","壳木林"},{"Dust","罪途"},{"Blasted_Steps","风蚀长阶"},{"Under","圣堡工厂"},{"Song_Gate","巨扉圣门"},{"Library","低语书库"},{"Arborium","忆廊"},{"Peak","雪灵山"},{"Cradle","摇篮圣所"},{"Slab","罪石牢狱"},{"Wisp","火灵竹丛"},{"Pharloom_Bay","纺络湾"},{"Coral_Caves","珊瑚峡谷"},{"Abyss","深渊"},{"Wilds","远野"},{"Ward","白愈厅"},{"Swamp","腐汁泽"},{"Weavehome","阿特拉织巢"},{"Hang","高庭"},{"Aqueduct","腐殖渠"},{"Cog","机枢核心"},{"Kelp_Forest","溺亡海渊"},{"Galleon","无畏号"},{"Bay_Fort","劫掠者堡垒"},{"Bay_Island","加莫加"},{"Bay_Mansion","盐沫庄园"},{"Bay_Island_Test","尖滩礁"},{"Bay_Island_Clam","蛤咬湾"},{"Bay_Island_Pillars","大石柱群"},{"Bay_Island_Tavern","咸壳酒馆"},{"Bay_Island_Twins","双子岛"},{"BlueIsland","加莫加"},{"Undersea","地下海"}
    };
    static readonly Dictionary<string,Vector2> islands=new Dictionary<string,Vector2>{
        {"Kelp_Forest",new Vector2(6900,590)},{"Bay_Island",new Vector2(8610,630)},{"Bay_Fort",new Vector2(6760,1670)},{"Galleon",new Vector2(8620,1630)},{"Bay_Mansion",new Vector2(6270,2620)},{"Bay_Island_Test",new Vector2(7660,2620)},{"Bay_Island_Clam",new Vector2(8900,2650)},{"Bay_Island_Tavern",new Vector2(6430,3590)},{"Bay_Island_Pillars",new Vector2(7570,3590)},{"Bay_Island_Twins",new Vector2(8730,3590)}
    };
    static readonly Dictionary<Type,Dictionary<string,System.Reflection.FieldInfo>> mapFields=new Dictionary<Type,Dictionary<string,System.Reflection.FieldInfo>>();
    static object Data(object obj,string key){
        var t=obj.GetType();Dictionary<string,System.Reflection.FieldInfo> cache;
        if(!mapFields.TryGetValue(t,out cache))mapFields[t]=cache=new Dictionary<string,System.Reflection.FieldInfo>();
        System.Reflection.FieldInfo field;
        if(!cache.TryGetValue(key,out field))cache[key]=field=AccessTools.Field(t,key);
        return field==null?null:field.GetValue(obj);
    }
    static readonly System.Reflection.FieldInfo current=AccessTools.Field(typeof(GameMap),"currentScene");
    static float Dist(Vector2 a,Vector2 b){return (a-b).sqrMagnitude;}
    const string SummitRoom="Bay_Treasure_Island", CentipedeRoom="Bellway_Centipede_Arena";
    Texture2D summitTerrain, centipedeTerrain;
    static int InsetRank(Floor r){return r.s==CentipedeRoom?2:r.s==SummitRoom?1:0;}
    static bool StoryRoom(string s){return s==SummitRoom || s==CentipedeRoom || s=="Abyss_Cocoon";}
    bool UnavailablePath(Pin p){
        if(p==null || p.mark==null)return false;
        if(p.mark.id=="479743")return Find("Belltown_Room_Fisher")==null;
        if(p.mark.id=="479750")return Find("Cog_11_Destroyed")==null;
        return false;
    }
    bool StoryTrip(Pin p){return UnavailablePath(p) || (p!=null && p.room!=null && p.room.s!=here && (StoryRoom(here) || StoryRoom(p.room.s)));}
    string StoryNotice(Pin p){
        if(UnavailablePath(p))return "未确认通行，仅标位置";
        if(p.room.s==CentipedeRoom)return "从遇袭的钟道站进入战场";
        if(p.room.s==SummitRoom)return "海上行程，请按剧情前往";
        if(p.room.s=="Abyss_Cocoon")return "按最终潜跃的剧情前往";
        return "请先离开当前剧情场景";
    }
    // Precomputed horizontal runs of static terrain. No CPU buffers after upload.
    static Texture2D InsetTerrain(int width,int height,ushort[] spans){
        var pixels=new Color32[width*height];
        var rock=new Color32(95,127,151,255);
        var rim=new Color32(237,218,179,255);
        for(int i=0;i<spans.Length;i+=3){
            int offset=spans[i]*width;
            for(int x=spans[i+1];x<=spans[i+2];x++)pixels[offset+x]=rock;
        }
        for(int i=0;i<spans.Length;i+=3){
            int offset=spans[i]*width;
            for(int x=spans[i+1];x<=spans[i+2];x++){
                int at=offset+x;
                if(x==spans[i+1] || x==spans[i+2] || at+width>=pixels.Length || pixels[at+width].a==0)pixels[at]=rim;
            }
        }
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,true);
        texture.wrapMode=TextureWrapMode.Clamp;
        texture.filterMode=FilterMode.Trilinear;
        texture.SetPixels32(pixels);texture.Apply(true,true);
        return texture;
    }
    void DrawSupplement(string scene,Rect box){
        if(scene==SummitRoom){
            if(!summitTerrain)summitTerrain=InsetTerrain(600,200,new ushort[]{0,223,330,1,223,330,2,223,330,3,223,330,4,223,330,5,223,330,6,223,330,7,223,330,12,294,301,13,287,303,14,287,304,15,285,304,16,285,304,17,285,304,18,284,304,19,284,304,20,283,304,21,283,304,22,283,308,23,283,310,24,282,313,25,282,314,26,281,294,27,281,294,32,293,295,33,288,299,34,287,301,35,285,302,36,284,303,37,283,303,38,279,303,39,279,303,40,279,303,41,279,303,42,279,303,43,279,303,44,279,303,45,279,303,46,279,303,47,279,303,48,279,303,49,279,303,50,278,303,51,277,303,52,276,304,53,276,306,54,276,306});
            GUI.DrawTexture(box,summitTerrain);
        }else if(scene==CentipedeRoom){
            if(!centipedeTerrain)centipedeTerrain=InsetTerrain(191,43,new ushort[]{0,0,190,1,0,190,2,0,190,3,0,190,4,0,190,5,0,190,6,0,63,6,176,190,7,0,59,7,180,190,8,0,57,8,187,190,9,0,55,9,187,190,10,0,55,10,187,190,11,0,55,11,187,190,12,0,55,12,185,190,13,0,55,13,183,190,14,0,56,14,60,64,14,100,111,14,180,190,15,0,65,15,73,81,15,96,112,15,177,190,16,0,65,16,72,114,16,175,190,17,0,66,17,72,115,17,169,190,18,0,66,18,71,118,18,167,190,19,0,66,19,71,121,19,157,157,19,164,190,20,0,66,20,71,190,21,0,66,21,71,190,22,0,66,22,71,190,23,0,66,23,71,190,24,0,66,24,71,190,25,0,66,25,71,190,26,0,190,27,0,190,28,0,190,29,0,190,30,0,190,31,0,190,32,0,190,33,0,190,34,0,190,35,0,190,36,0,190,37,0,190,38,0,190,39,0,190,40,0,190,41,0,190,42,0,190});
            GUI.DrawTexture(box,centipedeTerrain);
        }
    }
    void ReleaseMap(){
        if(summitTerrain)UnityEngine.Object.Destroy(summitTerrain);
        if(centipedeTerrain)UnityEngine.Object.Destroy(centipedeTerrain);
        summitTerrain=centipedeTerrain=null;
        visibilityStamp++;layout.Invalidate();
        if(painter){painter.targetTexture=null;Destroy(painter.gameObject);}
        if(canvas){canvas.Release();Destroy(canvas);}
        warmRooms=warmWords=0;sortedEpoch=-1;painter=null;canvas=null;forms.Clear();pieces.Clear();labels.Clear();extra.Clear();
    }
    bool ReadShapes(){
        ReleaseMap();
        native=gm.gameMap;permit.Clear();
        var anchorsByRoom=new Dictionary<string,Vector2>(StringComparer.OrdinalIgnoreCase);
        var anchorParents=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var shifts=new Dictionary<string,Vector2>();
        foreach(var zone in (Array)Data(native,"mapZoneInfo")){
            if(zone==null)continue;
            var pp=Data(zone,"Parents") as Array;if(pp==null)continue;
            foreach(var p in pp){
                if(p==null)continue;var children=Data(p,"Maps") as IList;
                if(children==null)continue;
                var flag=Data(p,"PlayerDataBool") as string;
                var zoneRoot=Data(p,"Parent") as GameObject;
                foreach(var child in children){
                    var rm=Data(child,"GameMapScene") as GameMapScene;
                    if(!rm)continue;
                    permit[rm.name]=flag??"";
                    var t=rm.transform;var parent=t.parent;
                    if(!parent)continue;
                    var sr=rm.GetComponent<SpriteRenderer>();
                    var orig=Data(rm,"initialSprite") as Sprite;
                    if(!orig && sr)orig=sr.sprite;
                    var full=(int)rm.InitialState==1?Data(rm,"fullSprite") as Sprite:null;
                    if(!full)full=orig;
                    if(!sr || !full){
                        // The native compass uses the scene transform for rooms without a bounds sprite.
                        // Keep this independent of the neighbouring tile used for fog and labels.
                        var local=t.localPosition+parent.localPosition;
                        var group=parent;
                        if(zoneRoot && parent.parent==zoneRoot.transform){
                            group=zoneRoot.transform;local+=group.localPosition;
                        }
                        anchorsByRoom[rm.name]=new Vector2(2630+local.x*100,2210-local.y*100);
                        anchorParents[rm.name]=group.name;
                        continue;
                    }
                    string part=parent.name,label;
                    if(!words.TryGetValue(part,out label))label=part.Replace('_',' ');
                    var q=t.localPosition+parent.localPosition;
                    var mid=new Vector2(2630+q.x*100,2210-q.y*100);
                    var size=Vector2.Scale((Vector2)full.bounds.size,(Vector2)t.localScale)*100;
                    var col=(Color)Data(rm,"initialColor");if(col.maxColorComponent<.03f)col=Color.white;
                    var f=new Form{scene=rm,source=sr,hide=Data(rm,"hideCondition") as PlayerDataTest,parent=part,name=rm.name,flag=flag??"",mid=mid,size=size,label=label,color=col,intact=full,rough=(int)rm.InitialState==1 && orig!=full?orig:null};
                    pieces.Add(f);forms[rm.name]=f;
                }
            }
        }
        if(pieces.Count<20)return false;
        foreach(var cluster in pieces.GroupBy(f=>f.parent)){
            Vector2 anchor;
            if(!islands.TryGetValue(cluster.Key,out anchor))continue;
            float left=cluster.Min(f=>f.mid.x-f.size.x*.5f),right=cluster.Max(f=>f.mid.x+f.size.x*.5f);
            float top=cluster.Min(f=>f.mid.y-f.size.y*.5f),bot=cluster.Max(f=>f.mid.y+f.size.y*.5f);
            var shift=anchor-new Vector2((left+right)/2,(top+bot)/2);
            shifts[cluster.Key]=shift;
            foreach(var f in cluster)f.mid+=shift;
        }
        foreach(var r in levels.Values){
            Form main=null;forms.TryGetValue(r.s,out main);
            if(main==null)foreach(var region in r.reg)if(region.n!=null && forms.TryGetValue(region.n,out main))break;
            if(main==null)main=pieces.FirstOrDefault(f=>f.name.StartsWith(r.s+"_",StringComparison.OrdinalIgnoreCase));
            r.main=main;r.compassAnchor=null;
        }
        foreach(var r in levels.Values)if(r.main==null){
            var gate=r.exits.Select(e=>Find(e.to)).FirstOrDefault(t=>t!=null && t.main!=null);
            if(gate==null)continue;
            r.main=gate.main;
            Vector2 point,shift;
            if(!anchorsByRoom.TryGetValue(r.s,out point))continue;
            string group=anchorParents[r.s];
            if(shifts.TryGetValue(group,out shift))point+=shift;
            else if(islands.ContainsKey(group))continue;
            if(UseIndoorAnchor(r,point)){
                // Some island interiors use an anchor from the unshifted world map.
                // For a single reciprocal door use its real entrance if the anchor is off the parent map.
                Vector2 gap=point-gate.main.mid;
                if(r.exits.Length==1 && (Mathf.Abs(gap.x)>gate.main.size.x*.5f+30 || Mathf.Abs(gap.y)>gate.main.size.y*.5f+30)){
                    var outDoor=r.exits[0];
                    var entry=gate.exits.FirstOrDefault(e=>e.to==r.s && e.n==outDoor.dest && e.dest==outDoor.n);
                    if(entry!=null)point=Project(gate,gate.main,entry.x,entry.y);
                }
                r.compassAnchor=point;
            }
        }
        // Correct only named interiors which borrowed a full-size map or a similarly named sub-room.
        AlignRoom("Bay_Fort_Sub","Bay_Fort_07",111.83f,11.81f,0,anchorsByRoom);
        AlignRoom("Belltown_Room_doctor","Wisp_03",50.79f,5.916f,0,anchorsByRoom);
        AlignRoom("Belltown_basement","Belltown",84.63f,6.654f,1,anchorsByRoom);
        AlignRoom("Slab_Cell","Slab_13",35.97f,8.797f,1,anchorsByRoom);
        AlignRoom("Room_CrowCourt_02","Room_CrowCourt",60.0f,5.5f,2,anchorsByRoom);
        AlignRoom("Tut_05","Tut_04",87.0f,29.0f,2,anchorsByRoom);
        AlignRoom("Cradle_Destroyed_Challenge_Bench","Cradle_Destroyed_Challenge_02",57.0f,120.5f,2,anchorsByRoom);
        AlignRoom("Room_Caravan_Interior","Greymoor_08",52.71f,3.66f,0,anchorsByRoom);
        // Independent inset panels for scenes without a native world-map sprite.
        foreach(var r in levels.Values.Where(v=>v.main==null).OrderBy(InsetRank).ThenBy(v=>v.s)){
            int i=extra.Count;
            var f=new Form{name=r.s,parent="Insert",label=InsetLabel(r.s),flag="",mid=r.s==CentipedeRoom?new Vector2(5350,4590):new Vector2(5730+(i%10)*380,4340+(i/10)*250),
                size=new Vector2(292,148)};
            r.main=f;forms[r.s]=f;extra.Add(f);
        }
        string socketLabel=Local("UI|INV_NAME_CREST_SOCKET");
        FilterBook.socketName=string.IsNullOrEmpty(socketLabel)?"忆境纪念盒":socketLabel;
        foreach(var p in all){
            if(p.mark!=null && p.cat=="角色"){
                string label=null;
                switch(p.mark.id){
                case "477944": label="Titles|SHERMA_PILGRIM";break;
                case "478542": label="Titles|JUDGE_GATE_PILGRIM";break;
                case "481110": label="Titles|ENCLAVE_PILGRIM_ACT3";break;
                case "508624": label="Titles|ENCLAVE_PILGRIM_ACT2";break;
                case "508625": label="Titles|ENCLAVE_PILGRIM_ACT2_LARGE";break;
                case "512282": label="Titles|BB_PILGRIM_HORNED";break;
                case "512288": label="Titles|BB_PILGRIM_ROUND";break;
                case "512289": label="Titles|HH_PATRON_LEFT";break;
                case "512290": label="Titles|HH_PATRON_RIGHT";break;
                }
                if(label!=null){
                    string official=Local(label);
                    if(official.Length>0 && official.Length<=24 && official.IndexOf('\n')<0 &&
                        official.Any(ch=>ch>='\u3400' && ch<='\u9fff'))p.mark.title=official;
                }
            }
            p.area=Owner(p.room,p.x,p.y);
            p.xy=Project(p.room,p.area,p.x,p.y);
            if(p.mark!=null){
                if(p.mark.nativePosition && p.area!=null){
                    if(p.mark.links==null || p.mark.links.Length==1)p.mark.tile=p.area.name;
                }else{
                    if(!(p.kind=="bench" && p.room.s=="Aqueduct_05") && MarkId(p)!="1116260")p.xy=new Vector2(p.mark.mx,p.mark.my);
                    Form mapped;
                    if((p.Approx || (p.mark.displayRegion && p.room.s==p.mark.s)) && forms.TryGetValue(p.mark.tile,out mapped))p.area=mapped;
                }
            }
            p.text=FilterBook.Label(Title(p));p.detail=Local(p.desc);p.findText=null;
        }
        foreach(var cluster in pieces.GroupBy(f=>f.parent)){
            var first=cluster.First();
            labels[first.label]=new Vector2(cluster.Average(f=>f.mid.x),cluster.Min(f=>f.mid.y-f.size.y/2)-32);
        }
        campStamp=-1;BeginArt();
        Logger.LogInfo("原生房间 "+pieces.Count+"，场景关联 "+levels.Values.Count(r=>r.main!=null)+"，定位点 "+all.Count(p=>p.area!=null));
        return true;
    }
    static string InsetLabel(string s){
        if(s.StartsWith("Dust_Maze_"))return "迷宫 "+(s.EndsWith("crossing")?"岔路":s.EndsWith("Hall")?"终点":s.EndsWith("entrance")?"入口":s.Substring(10));
        if(s.StartsWith("Cradle"))return "摇篮试炼";
        switch(s){
            case SummitRoom:return "孵育崖";case CentipedeRoom:return "噬钟者战场";case "Bay_Submersible":return "潜艇";case "Bay_Raft":return "木筏";case "Room_Caravan_Spa":return "车队温泉";
            case "Abandoned_Town":return "荒镇";case "Abyss_Cocoon":return "深渊之茧";case "Ant_08":return "猎者小径";
            case "Memory_Needolin":return "丝弦记忆";case "Memory_Red":return "红色记忆";default:return "独立房间";
        }
    }
    int lastVisit;
    bool oldWorld;
    bool BuildMap(){
        if(native!=gm.gameMap || pieces.Count<20 || pieces[0].scene==null)if(!ReadShapes())return false;
        owned.Clear();annotated.Clear();visits.Clear();visits.UnionWith(pd.scenesVisited);
        foreach(var flag in permit.Values.Distinct())owned[flag]=flag.Length>0 && Flag(flag);
        bool change=false;
        foreach(var f in pieces){
            var test=f.hide;
            bool valid=test==null || !test.IsDefined || !test.IsFulfilled;
            bool unlocked=owned[f.flag],visited=Reached(f.name);
            bool seen=valid && (!ExploreView || (unlocked && visited));
            bool hint=valid && !seen && ExploreView && unlocked && f.rough;
            if(f.seen!=seen || f.hint!=hint)change=true;
            f.seen=seen;f.hint=hint;f.owned=unlocked;
            if(seen)annotated.Add(f.label);
        }
        foreach(var f in extra){
            bool seen=!ExploreView;if(f.seen!=seen)change=true;f.seen=seen;
        }
        if(change)visibilityStamp++;
        submarine=pd.UnlockedBaySubmersible;lastVisit=pd.scenesVisited.Count;oldWorld=pd.blackThreadWorld;
        if(change || !canvas)pendingPaint=true;
        return true;
    }
    int warmRooms;
    void PrimeRooms(int quota){
        if(!painter){
            var holder=new GameObject("Loom • Map camera");holder.transform.position=new Vector3(12800f,12600f,-20);
            DontDestroyOnLoad(holder);
            painter=holder.AddComponent<Camera>();painter.enabled=false;painter.orthographic=true;painter.orthographicSize=24;
            painter.aspect=2;painter.clearFlags=CameraClearFlags.SolidColor;painter.backgroundColor=new Color32(11,11,23,255);
            painter.cullingMask=1<<5;painter.allowHDR=false;painter.allowMSAA=false;
            painter.nearClipPlane=.01f;painter.farClipPlane=40f;painter.useOcclusionCulling=false;
        }
        int end=Mathf.Min(pieces.Count,warmRooms+quota);
        while(warmRooms<end){
                var f=pieces[warmRooms++];
                var go=new GameObject("Room");go.layer=5;go.transform.SetParent(painter.transform,false);
                go.transform.localPosition=new Vector3((f.mid.x-Width*.5f)*.01f,(Height*.5f-f.mid.y)*.01f,20);
                go.transform.localScale=f.scene.transform.localScale;
                var sr=go.AddComponent<SpriteRenderer>();var original=f.source;
                sr.enabled=false;sr.flipX=original.flipX;sr.flipY=original.flipY;f.draw=sr;
        }
    }
    void Paint(){
        EnsureArt();
        if(!pendingPaint && canvas && canvas.IsCreated())return;
        PrimeRooms(pieces.Count);
        if(!canvas){
            int w=Mathf.Min(mapPixels,SystemInfo.maxTextureSize);
            canvas=new RenderTexture(w,w/2,0,RenderTextureFormat.ARGB32);canvas.wrapMode=TextureWrapMode.Clamp;canvas.filterMode=FilterMode.Bilinear;
            painter.targetTexture=canvas;
        }
        if(!canvas.IsCreated() && !canvas.Create())throw new Exception("无法创建地图纹理");
        painter.gameObject.SetActive(true);
        foreach(var f in pieces){
            var sr=f.draw;sr.enabled=f.seen||f.hint;if(!sr.enabled)continue;
            var live=f.source;
            sr.sprite=f.hint?f.rough:f.scene.IsMapped&&live.sprite&&live.sprite!=f.rough?live.sprite:f.intact;
            var tint=f.color;tint.a=f.hint?.88f:1;sr.color=tint;sr.sortingOrder=f.hint?0:1;
        }
        try{painter.Render();pendingPaint=false;}finally{painter.gameObject.SetActive(false);}
    }
    Floor Find(string name){Floor r;return name!=null && levels.TryGetValue(name,out r)?r:null;}
    void AlignRoom(string interior,string exterior,float x,float y,int mode,Dictionary<string,Vector2> anchors){
        if(forms.ContainsKey(interior))return;
        var room=Find(interior);var gate=Find(exterior);
        if(room==null || gate==null || gate.main==null || room.reg.Length!=0)return;
        var parent=gate.main;Vector2 point;
        if(mode==1){
            if(!anchors.TryGetValue(interior,out point))return;
            var delta=point-parent.mid;
            if(Mathf.Abs(delta.x)>parent.size.x*.5f+1 || Mathf.Abs(delta.y)>parent.size.y*.5f+1)return;
        }else if(mode==2){
            if(!gate.compassAnchor.HasValue)return;
            point=gate.compassAnchor.Value;
        }else{
            parent=Owner(gate,x,y)??parent;
            point=Project(gate,parent,x,y);
        }
        room.main=parent;room.compassAnchor=point;
    }
    Form Owner(Floor r,float x,float y){
        if(r==null)return null;
        Form picked=r.main;float best=float.MaxValue;
        foreach(var e in r.reg){
            if(e.n==null || Mathf.Abs(x-e.x)>e.w*.5f || Mathf.Abs(y-e.y)>e.h*.5f)continue;
            if(e.outline!=null && !InRegion(e.outline,x,y))continue;
            Form area;
            if((e.w*e.h<best || e.n=="Abyss_09_top") && forms.TryGetValue(e.n,out area)){
                if(e.n=="Abyss_09_top")return area;
                best=e.w*e.h;picked=area;
            }
        }
        return picked;
    }
    static bool InRegion(float[] vertices,float x,float y){
        bool hit=false;
        for(int i=0,j=vertices.Length-2;i+1<vertices.Length;j=i,i+=2){
            float ax=vertices[i],ay=vertices[i+1],bx=vertices[j],by=vertices[j+1];
            if((ay>y)!=(by>y) && x<ax+(y-ay)*(bx-ax)/(by-ay))hit=!hit;
        }
        return hit;
    }
    // Only rooms borrowing a drawable neighbour reach this test. Do not change
    // independent insets, moving vehicles or disconnected challenge screens.
    static bool UseIndoorAnchor(Floor r,Vector2 point){
        if(!(point.x>0 && point.x<Width && point.y>0 && point.y<Height))return false;
        if(r.main==null || r.main.parent=="Insert" || r.s=="Bay_Raft" || r.s=="Bay_Submersible")return false;
        foreach(var g in r.exits){
            if(g.to==r.s || string.IsNullOrEmpty(g.dest))continue;
            if(g.dest.StartsWith("door",StringComparison.OrdinalIgnoreCase))return true;
        }
        // A few interiors are entered from either side of the same street.
        return r.exits.Length>1 && r.exits.All(g=>g.to==r.exits[0].to) && r.pins.Any(p=>p.kind=="bench");
    }
    static Vector2 Project(Floor r,Form area,float x,float y){
        if(area==null)return Vector2.zero;
        if(r==null || r.main==null)return area.mid;
        if(r.compassAnchor.HasValue && area==r.main)return r.compassAnchor.Value;
        var baseForm=r.main;
        // MapSceneRegion visitation usually leaves the compass transform intact.
        // Only the upper Abyss room has a full-sized alternate bound.
        if(area!=baseForm && r.s=="Abyss_09" && area.name=="Abyss_09_top")baseForm=area;
        return baseForm.mid+new Vector2((Mathf.Clamp01(x/r.w)-.5f)*baseForm.size.x,(.5f-Mathf.Clamp01(y/r.h))*baseForm.size.y);
    }
    void Locate(){
        located=false;var r=Find(here);var pos=hero.transform.position;
        Form area=Owner(r,pos.x,pos.y);
        var cur=current.GetValue(native) as GameMapScene;
        if(cur && (cur.name==here || cur.name.StartsWith(here+"_")) && forms.ContainsKey(cur.name))area=forms[cur.name];
        if(area==null)return;
        playerArea=area.name;player=Project(r,area,pos.x,pos.y);located=true;
    }
    bool CanShow(string name){Form f;return name!=null && forms.TryGetValue(name,out f) && f.seen;}
    PathNode Node(){return new PathNode{area=playerArea,x=player.x,y=player.y};}
    void Track(){
        // The controller may temporarily reject inputs during a continuous move.
        // Separate real discontinuities from that input lock before sampling.
        var state=hero.cState;
        if(transit || !located || pd.health<=0 || state==null || gm.RespawningHero ||
           state.dead || state.hazardDeath || state.hazardRespawning || state.transitioning ||
           hero.transitionState!=0 || state.isCaptured || state.isInCutsceneMovement || ToolItemManager.IsInCutscene){
            recorder.Break();return;
        }
        if(!recorder.Due(profile.path,playerArea,player.x,player.y,now>=trackAt))return;
        if(gm.isPaused || state.isPaused || pd.isInventoryOpen || Time.timeScale<=0 || settings)return;
        trackAt=now+.22f;
        if(pd.scenesVisited.Count!=lastVisit || oldWorld!=pd.blackThreadWorld)rebuild=true;
        if(recorder.Sample(profile.path,playerArea,player.x,player.y))dirty=true;
    }
    public readonly List<Gate> route=new List<Gate>();
    readonly List<Vector2> steps=new List<Vector2>();
}
}
