using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
namespace Loom {
public sealed partial class Atlas {
    // Resolve game-owned sprites at runtime. No textures are written to disk.
    readonly Dictionary<string,Rect> uv=new Dictionary<string,Rect>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> categoryArt=new Dictionary<string,string>();
    readonly Dictionary<string,Sprite> sprites=new Dictionary<string,Sprite>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> assetArt=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> taskArt=new Dictionary<string,string>();
    RenderTexture bookArt;
    int idleFrames,walkFrames;
    static FieldInfo Reflect(object o,string f){
        for(var t=o.GetType();t!=null;t=t.BaseType){
            var a=t.GetField(f,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
            if(a!=null)return a;
        }return null;
    }
    static string FieldSprite(object o,params string[] fieldsToTry){
        if(o==null)return null;
        foreach(string f in fieldsToTry){
            var info=Reflect(o,f);if(info==null)continue;
            var sp=info.GetValue(o) as Sprite;if(sp)return sp.name;
        }return null;
    }
    static object Part(object o,string f){return o==null?null:Reflect(o,f)==null?null:Reflect(o,f).GetValue(o);}
    System.Collections.IEnumerator artWork;
    readonly List<string> shopKeys=new List<string>();
    bool artFailedOnce;
    void BeginArt(){
        if(bookArt && bookArt.IsCreated() && artWork==null)return;
        DropArt();
        artFailedOnce=false;artWork=Catalog();
    }
    bool StepArt(){
        if(artWork==null)return false;
        try{if(artWork.MoveNext())return true;}
        catch(Exception failure){Logger.LogWarning("图标加载异常 "+failure);artFailedOnce=true;}
        artWork=null;
        if(!bookArt || artFailedOnce){artFailedOnce=true;DropArt();}
        return true;
    }
    void EnsureArt(){
        if(artWork==null && bookArt && bookArt.IsCreated())return;
        if(artFailedOnce)return;
        if(artWork==null)BeginArt();
        // Drawing can start immediately with simple pins. Late work is drained in Update.
    }
    System.Collections.IEnumerator Catalog(){
        int counter=0;
        var spriteList=Resources.FindObjectsOfTypeAll<Sprite>();
        yield return null;
        foreach(var s in spriteList){
            if(++counter%96==0)yield return null;
            if(!s || !s.texture)continue;
            var name=s.name;
            if(name.StartsWith("Shop_map_icon",StringComparison.Ordinal))shopKeys.Add(name);
            if(!sprites.ContainsKey(name)||s.texture.name.Contains("journal_enemy_icons"))sprites[name]=s;
        }
        spriteList=null;
        yield return null;
        var items=Resources.FindObjectsOfTypeAll<ScriptableObject>();
        yield return null;
        foreach(var a in items){
            if(++counter%96==0)yield return null;
            if(!a)continue;
            var t=a.GetType().Name;
            string icon=null;
            switch(t){
                case "Quest":case "MainQuest":case "SubQuest":
                    icon=First(WishIcon(a.name),FieldSprite(a,"rewardIcon","typeIcon"),FieldSprite(Part(a,"questType"),"icon"));
                    if(icon!=null)taskArt[a.name]=icon;
                    continue;
                case "EnemyJournalRecord":icon=FieldSprite(a,"iconSprite");break;
                case "ToolItemBasic":case "ToolItemSkill":icon=FieldSprite(a,"inventorySprite","hudSprite");break;
                case "ToolItemToggleState":icon=FieldSprite(Part(a,"offState"),"InventorySprite","HudSprite");break;
                case "ToolItemCycleState":
                    var states=Part(a,"states") as System.Collections.IList;
                    if(states!=null && states.Count>0)icon=FieldSprite(states[0],"InventorySprite","HudSprite");
                    break;
                case "ToolCrest":icon=FieldSprite(a,"crestSprite");break;
                case "CollectableRelic":icon=FieldSprite(Part(a,"<RelicType>k__BackingField"),"typeIcon");break;
                case "ShopItem":icon=FieldSprite(a,"itemSprite");break;
                case "CollectableItemReelbug":case "CollectableItemBasic":case "CollectableItemMemento":
                case "CollectableItemToolDamage":case "DeliveryQuestItem":case "DeliveryQuestItemStandalone":
                case "CollectableItemRelicType":case "PlayerDataCollectable":case "PrefabCollectable":
                case "MateriumItem":case "CurrencyCollectable":icon=FieldSprite(a,"icon","typeIcon");break;
            }
            if(!string.IsNullOrEmpty(icon)){
                assetArt[a.name]=icon;
                if(t.StartsWith("ToolItem",StringComparison.Ordinal) && KitKeys.Contains(a.name))kitIcons[a.name]=icon;
            }
        }
        items=null;
        yield return null;
        foreach(var c in classes)categoryArt[c.Key]=First(c.Value,"quest_map_icon_round_style");
        for(int i=0;i<all.Count;i++){
            var pin=all[i];pin.art=ForPin(pin);
            if(i%32==31)yield return null;
        }
        yield return null;
        foreach(var item in PrepareArt())yield return null;
    }
    string First(params string[] candidates){
        foreach(var k in candidates)if(!string.IsNullOrEmpty(k) && sprites.ContainsKey(k))return k;
        return null;
    }
    static string Lookup(Dictionary<string,string> input,string key){string value;return !string.IsNullOrEmpty(key)&&input.TryGetValue(key,out value)?value:null;}
    string WishIcon(string k){
        if(string.IsNullOrEmpty(k))return null;
        if(k.EndsWith(" Pre"))k=k.Substring(0,k.Length-4);
        if(k.StartsWith("Courier Delivery "))return k.EndsWith("Slave")?"Hornet_Item_Egg":k.EndsWith("Mask Maker")?"Icon_Courier_Supplies_Lacquer":"Icon_Courier_Supplies";
        if(k.StartsWith("Bay Final Treasure"))return "Lodestone_kelptype";
        if(k.StartsWith("Courier Bay"))return "quest_map_icon_courier";
        switch(k){
            case "Shell Flowers":return "_0007_shell_flower_purple_icon";
            case "Mossberry Collection":case "Mossberry Collection 1":return "I_moss_berry";
            case "Shiny Bell Goomba":return "Hornet_icon_bell_clapper";
            case "Save the Fleas":return "pin_flea";
            case "Flea Games":return "QI_Flea";
            case "Save Courier Short":return "quest_map_icon_courier";
            case "Save Courier Tall":return "QI_courier";
            case "Shakra Final Quest":return First("shakra_wish","T_Compass");
            case "Save City Merchant":return "pin_shop";
            case "Save City Merchant Bridge":return "pin_shop_shop_icon";
            case "Rock Rollers":return "bone_roller_rock_icon";
            case "Pilgrim Rags":return "Hornet_icon_pilgrim_shawl";
            case "Song Pilgrim Cloaks":return "icon_song_shawl";
            case "Roach Killing":return "icon_roach_organ";
            case "Fine Pins":return "M_pyns";
            case "Brolly Get":return "Hornet_spine_cores";
            case "Crow Feathers":return "Hornet_craw_scrap";
            case "Extractor Blue":return "Icon_Inv_Blue_Health_Jar_0001_3";
            case "Extractor Blue Worms":return "Icon_Inv_Blue_Health_Blood";
            case "Huntress Quest":return "icon_meat_skewered";
            case "Huntress Quest Runt":return "icon_meat_sliced";
            case "Ant Trapper":return "Gilly_Doll";
            case "Skull King":return "M_tusk";
            case "Broodmother Hunt":return "Brood_Mother_Eye_Icon";
            case "Beastfly Hunt":return "M_crest";
            case "Great Gourmand":return "gourmand_wish";
            case "Steel Sentinel":case "Steel Sentinel Pt2":return "pin_steel_servant";
            case "Soul Snare":return "quest_map_icon_snare";
            case "Wood Witch Curse":return "mandrake_icon0000";
            case "Doctor Curse Cure":return "Silk_Grub_cursed0004";
            case "A Pinsmiths Tools":return "oil_phial";
            case "Bay Gull Eggs":return "Hornet_icon_bay_egg";
            case "Giant Gull Hunt":return "Bay_Groll_Plume";
            case "Bay Linecaster":return "QI_catch";
            case "Retrieve Fishing Hooks":return "reelbug_lure";
            case "Obtain Lightning Shield":return "Bay_lightning_rod";
            case "Building Materials":return "I_shell_shard_icon_large";
            case "Building Materials (Bridge)":return "Hornet_Tool_Metal";
            case "Building Materials (Statue)":return "Fixer_Hornet_Statue";
            case "Belltown House Start":return "belltown_house_key";
            case "Belltown House Mid":return "inventory_hornet_flag";
            case "Bay Donation 1":return "I_sub_hang_shells";
            case "Bay Donation 2":return "pearl_rosary_cluster";
            case "Songclave Donation 1":return "QI_donate";
            case "Songclave Donation 2":return "I_rosary_necklace_0001_2";
            case "Pinstress Battle":return "pinstress_wish";
            case "Garmond Black Threaded":return "garmond_memento";
            case "Tormented Trobbio":return "trobbio";
            case "Save Sherma":return "Song Pilgrim 01";
            case "Song Knight":return "grey_warrior_memento";
            case "Sprintmaster":case "Sprintmaster Race":return "T_icon_sprintmaster";
            case "Destroy Thread Cores":return "QI_Main_Black";
            case "The Threadspun Town":return "quest_map_icon_haunted_town";
            case "Citadel Seeker":return "quest_map_icon_citadel_seeker";
            case "Citadel Investigate":return "quest_map_icon_songshrines";
            case "Citadel Ascent":return "quest_map_icon_grand_gate_final";
            case "Citadel Ascent Melodies":return "quest_icon_large__0007_harp";
            case "Bellbeast Rescue":return "quest_map_icon_bellbeast";
            case "Diving Bell Pt1 Inspect":return "quest_map_icon_shaman";
            case "Diving Bell Pt2 Ballow":return "Hornet_icon_bell_clapper";
            case "Diving Bell Pt3 Descend":return "QI_Main_Black_Finale";
            case "Black Thread Pt3 Escape":return "quest_map_icon_arrow";
            case "Black Thread Pt4 Return":return "quest_map_icon_shaman";
            case "Black Thread Pt5 Heart":return "clover_prince_heart0000";
            case "Black Thread Pt6 Flower":return "I_white_flower";
            case "Bay Crest Pt2":return "QI_Bay_Map";
            case "Bay Crest Pt3":return "Crest_Seafarer";
        }return null;
    }
    static readonly Dictionary<string,string> classes=new Dictionary<string,string>{
        {"长椅","pin_bench"},{"钟道车站","pin_stag_station"},{"气流管站","pin_tube_station"},{"码头","pin_boat"},
        {"地图商人","I_quill_and_map"},{"商铺","pin_shop"},{"商品","I_rosary_icon_clean"},{"任务板","QI_Rumor_clean"},
        {"主线任务","QI_Main_0001_1"},{"任务","QI_Rumor"},{"任务道具","QI_gather"},{"机关零件","cog_heart_pieces"},
        {"花苞","_0007_shell_flower_purple_icon"},{"苔莓","I_moss_berry"},{"蚤群","pin_flea"},{"面具碎片","Hornet_Spool_Upgrade_Shop_Icon_Heart"},
        {"丝线轴","Hornet_Spool_Upgrade_Shop_Icon"},{"丝之心","silk_heart_inv_icon"},{"记忆锁坠","Charm_Notch"},{"工艺金属","Hornet_Tool_Metal"},
        {"苍白油","oil_phial"},{"纹章","Hornet_Inv_pane_icons_0001_crest"},{"能力","I_crimson_cloak"},{"丝灵技能","S_thread_dash"},
        {"工具","Icon_Pristine_Core"},{"装备升级","icon_tool_kit_upgrade"},{"纪念物","surface_memento"},{"遗物","Hornet_icon_0004_R_ancient_egg"},
        {"骨卷","Hornet_icon_0002_R_bone_record"},{"诗篇圆筒","Hornet_icon_0000_R_psalm_cylinder"},{"织者记录","Hornet_icon_0002_R_weaver_record"},
        {"约章钥印","Hornet_icon_0000_R_seal_chit"},{"钥匙","I_token_of_faith"},{"地区地图","I_map"},{"钱袋","I_rosary_necklace_0000_3"},
        {"念珠矿脉","I_rosary_icon_clean"},{"念珠宝箱","I_rosary_necklace_0001_2"},{"贝壳碎片","I_shell_shard_icon_large"},
        {"补给品","Hornet_Tool_Metal_Pouch"},{"材料","materium"},{"钓鱼点","QI_catch"},{"垂钓物品","reelbug_memento"},{"诱饵","reelbug_lure"},
        {"角色","Pilgrim 01"},{"首领","QI_Hunt_Grand"},{"强敌","QI_Hunt"},{"敌群","QI_Journal"},{"黑线核心","QI_Main_Black"},
        {"战斗场地","QI_Hunt_Grand"},{"隐藏通路","H_symbols__0007_r_marker"},{"易碎墙壁","H_symbols__0008_y_marker"},
        {"单向通路","quest_map_icon_arrow"},{"机关","M_songsteel_cogs"},{"门锁","I_key_whiteward"},{"升降机","pin_tube_station"},
        {"丝茧","silk_heart_inv_icon_empty"},{"生命茧","Plasmium_Gland0000"},{"丝线植物","icon_silk_materium"},{"圣所","QI_Main_bellshrines"},
        {"朝圣钟","Hornet_icon_bell_clapper"},{"试炼","QI_sprintmaster"},{"乐曲","quest_icon_large__0007_harp"},{"记忆","clover_prince_heart0000"},
        {"记忆球","Icon_Pristine_Core"},{"题字","I_quill"},{"休息处","pin_bench_bell"},{"机关门","I_key_architect"},{"出入口","quest_map_icon_arrow"},
        {"快速通道","H_symbols__0011_y_marker"},{"传送门","quest_map_icon_shaman"},{"猎人日志","QI_Journal"},{"成就","completion_blank"},
        {"丝墙","S_thread_sphere"},{"丝弦门","quest_icon_large__0007_harp"},{"彩蛋","Hornet_Item_Egg"},{"其他地点","H_symbols__0003_p_marker_bronze"},
        {"特殊地点","quest_map_icon_round_style"},{"丝噬虫","Silk_Grub_suck0003"}
    };
    string Special(Pin p){
        if(p.cat=="角色"){
            if(MarkId(p)=="478228")return "Hornet_Inv_pane_icons_0001_crest";
            if(MarkId(p)=="478764")return "QI_Main__0002_librarian";
            var a=(p.n+" "+p.text).ToLowerInvariant();
            if(a.Contains("garmond")||a.Contains("加蒙德"))return "Garmond";
            if(a.Contains("shakra")||a.Contains("沙克拉"))return "Shakra";
            if(a.Contains("green prince")||a.Contains("绿王子"))return "Map_Q_icon_green_prince";
            if(a.Contains("lace npc")||a.Contains("蕾丝"))return "Lace";
            if(a.Contains("seth")||a.Contains("赛斯"))return "Seth";
            if(a.Contains("song knight"))return "Song Knight";
            if(a.Contains("mushroom"))return "QI_herald";
            if(a.Contains("caravan")||a.Contains("跳蚤"))return "pin_flea";
            if(a.Contains("sherma")||a.Contains("谢尔玛"))return "Song Pilgrim 01";
            if(a.Contains("priest")||a.Contains("看守")||a.Contains("caretaker"))return "Song Pilgrim Maestro";
            if(a.Contains("librarian"))return "QI_Main__0002_librarian";
            if(a.Contains("pinstress"))return "Pinstress Boss";
            if(a.Contains("travel tube"))return "pin_tube_station";
            if(a.Contains("boat"))return "pin_boat";
            if(a.Contains("crow"))return "craw_court_memento";
            if(a.Contains("enclave"))return a.Contains("simple")?"Pilgrim 03 Song":"Song Pilgrim 02";
            if(a.Contains("snail")||a.Contains("萨满"))return "quest_map_icon_shaman";
            if(a.Contains("fisher"))return "Pilgrim Fisher";
            return "Pilgrim 01";
        }
        if(p.kind=="crest"){
            string suffix="";
            switch(p.key){
                case "Warrior":suffix="0001_beast";break;case "Reaper":suffix="0005_reaper";break;case "Witch":suffix="0006_witch";break;
                case "Spell":suffix="0007_shaman";break;case "Toolmaster":suffix="0000_mechanist";break;case "Wanderer":suffix="0004_wanderer";break;
                default:return "Crest_Seafarer";
            }return "Hornet_Inv_crest_icon_small__"+suffix;
        }
        if(p.cat=="能力")switch(p.flag){
            case "hasDash":return "Inv_0029_spell_core_outer_icons_0000_1_sprint";case "hasSuperJump":return "S_thread_sphere";
            case "hasBrolly":return "I_spine_cloak";case "hasNeedolin":return "quest_icon_large__0007_harp";case "hasChargeSlash":return "T_longneedle";
            case "hasWalljump":return "Inv_0029_spell_core_outer_icons_0000_1_wall_jump";case "hasHarpoonDash":return "Inv_0029_spell_core_outer_icons_0000_1_harpoon_dash";
        }
        if(p.cat=="地区地图"&&!string.IsNullOrEmpty(p.flag)){
            var area=p.flag.Replace("Has","").Replace("Map","").ToLowerInvariant();
            switch(area){
                case "mossgrotto":area="moss";break;case "citadelunderstore":area="understore";break;
                case "judgesteps":area="steps";break;case "huntersnest":area="hunters_march";break;case "wilds":area="fields";break;
                case "coral":area="coral_cave";break;case "dustpens":area="sinners";break;case "hang":area="conductor";break;
            }
            string suffix="_"+area;
            for(int i=0;i<shopKeys.Count;i++)if(shopKeys[i].EndsWith(suffix,StringComparison.Ordinal))return shopKeys[i];
            return null;
        }

        if(p.q=="Shiny Bell Goomba")return "Hornet_icon_bell_clapper";
        if(p.cat=="任务"||p.cat=="主线任务"||p.cat=="任务道具")return First(WishIcon(p.key),Lookup(taskArt,p.key));
        return null;
    }
    string ForPin(Pin p){
        // All bench types share one glyph. Toll and availability belong to Access, not artwork.
        if(p.kind=="bench" || p.cat=="长椅")return Lookup(categoryArt,"长椅");
        string n=p.n??"";int suffix=n.IndexOf(" (");if(suffix>0)n=n.Substring(0,suffix);
        return First(p.mark==null?null:p.mark.sprite,Special(p),Lookup(assetArt,p.mark!=null?p.mark.enemy:null),Lookup(assetArt,p.key),Lookup(assetArt,n),Lookup(assetArt,n.Replace("(Clone)","").Trim()),
          Lookup(taskArt,p.key),Lookup(categoryArt,p.cat));
    }
    void DropArt(){
        var unfinished=artWork as IDisposable;
        artWork=null;if(unfinished!=null)unfinished.Dispose();shopKeys.Clear();assetArt.Clear();sprites.Clear();taskArt.Clear();
        if(bookArt){bookArt.Release();Destroy(bookArt);}
        bookArt=null;uv.Clear();categoryArt.Clear();kitIcons.Clear();idleFrames=walkFrames=0;
    }
    IEnumerable<int> PrepareArt(){
        GameObject root=null;var scratch=new List<Mesh>();
        try{
            var names=new HashSet<string>(categoryArt.Values,StringComparer.OrdinalIgnoreCase);
            foreach(var item in kitIcons.Values)names.Add(item);
            foreach(var p in all)if(p.art!=null)names.Add(p.art);
            int columns=Mathf.CeilToInt(Mathf.Sqrt(names.Count+24));
            int pitch=Math.Min(iconPixels,SystemInfo.maxTextureSize/columns);
            int res=columns*pitch;
            if(pitch<24 || res>SystemInfo.maxTextureSize)throw new Exception("图标纹理尺寸超限");
            yield return 0;
            root=new GameObject("Loom • Pins");DontDestroyOnLoad(root);root.transform.position=new Vector3(-11000,-12000,-20);
            var cam=root.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=columns*.5f;cam.aspect=1;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;cam.allowHDR=false;cam.allowMSAA=false;
            cam.cullingMask=1<<5;cam.nearClipPlane=.1f;cam.farClipPlane=40;cam.useOcclusionCulling=false;
            bookArt=new RenderTexture(res,res,0,RenderTextureFormat.ARGB32){useMipMap=true,autoGenerateMips=true,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            if(!bookArt.Create())throw new Exception("无法创建图标纹理");cam.targetTexture=bookArt;
            yield return 0;
            int built=0;
            foreach(string key in names){
                if(++built%36==0)yield return 0;
                Sprite sp;if(key==null || !sprites.TryGetValue(key,out sp))continue;
                var node=Cell(root,key,columns,sp.bounds);node.AddComponent<SpriteRenderer>().sprite=sp;
            }
            yield return 0;
            var compass=Data(native,"compassIcon") as GameObject;
            var live=compass?compass.GetComponent<tk2dSprite>():null;
            if(live){
                var definitions=live.Collection.spriteDefinitions;
                foreach(var action in new[]{"idle","walk"}){
                    int n=0;
                    foreach(var def in definitions.Where(v=>v!=null && v.name!=null && v.name.StartsWith("Map_Knight_Pin_Compass_"+action)).OrderBy(v=>v.name).Take(action=="idle"?2:5)){
                        var mesh=new Mesh();scratch.Add(mesh);
                        mesh.vertices=def.positions;mesh.uv=def.uvs;mesh.triangles=def.indices;
                        mesh.colors32=Enumerable.Repeat(new Color32(255,255,255,255),def.positions.Length).ToArray();
                        mesh.RecalculateBounds();
                        var obj=Cell(root,action+(n++),columns,mesh.bounds);
                        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                        obj.AddComponent<MeshRenderer>().sharedMaterial=def.materialInst?def.materialInst:def.material;
                    }
                    if(action=="idle")idleFrames=n;else walkFrames=n;
                }
            }
            yield return 0;
            cam.Render();cam.targetTexture=null;
            root.SetActive(false);
            yield return 0;
            Logger.LogInfo("图集 "+res+"px，地图 "+mapPixels+"px，原生图标 "+names.Count+"，分类 "+classes.Count(k=>sprites.ContainsKey(k.Value))+"/"+classes.Count+"，任务图 "+all.Where(p=>p.cat=="任务"||p.cat=="主线任务").Select(p=>p.art).Distinct().Count()+"，指南针 "+idleFrames+" / "+walkFrames);
        }
        finally{
            if(root){root.SetActive(false);Destroy(root);}
            foreach(var m in scratch)Destroy(m);
            shopKeys.Clear();sprites.Clear();assetArt.Clear();taskArt.Clear();
        }
    }
    GameObject Cell(GameObject root,string key,int cols,Bounds box){
        int i=uv.Count;float x=i%cols,y=i/cols;
        uv[key]=new Rect((x+.015f)/cols,(y+.015f)/cols,.97f/cols,.97f/cols);
        var go=new GameObject("Pin");go.layer=5;go.transform.SetParent(root.transform,false);
        float scale=.90f/Mathf.Max(.001f,box.size.x,box.size.y);
        go.transform.localScale=Vector3.one*scale;
        go.transform.localPosition=new Vector3(x+.5f-cols*.5f,y+.5f-cols*.5f,20)-box.center*scale;
        return go;
    }
    bool DrawArt(string key,Vector2 pt,float size,bool dull){
        Rect src;
        if(artWork!=null || key==null||!bookArt||!uv.TryGetValue(key,out src))return false;
        Color old=GUI.color;
        if(dull)GUI.color=new Color(.53f,.53f,.58f,old.a*.82f);
        GUI.DrawTextureWithTexCoords(At(pt,size),bookArt,src,true);GUI.color=old;
        return true;
    }
    void Symbol(Pin p,Vector2 pt,float diameter,bool dull=false,bool stamp=true){
        if(stamp)diameter=MapControls.Size(diameter,pinScale.Value,p.Service||p.cat=="长椅"||p.cat=="钟道车站"||p.cat=="气流管站"||p.cat=="码头");
        if(DrawPortrait(p,pt,diameter,dull))return;
        if(!DrawArt(p.art,pt,diameter,dull))Symbol(p.cat,pt,diameter,dull);
    }
    void MapGlyph(Pin p,Vector2 point,float basis,float benchDiameter){
        if(p.kind=="bench" || p.cat=="长椅")Symbol(p,point,benchDiameter,p.locked,false);
        else Symbol(p,point,basis,p.locked);
    }
    void Compass(Vector2 pt,float d){
        var move=!opened && hero && Mathf.Abs(hero.current_velocity.x)>.1f && walkFrames>0;
        int count=move?walkFrames:idleFrames;if(count==0)return;
        int frame=(int)(now*(move?10:2))%count;
        DrawArt((move?"walk":"idle")+frame,pt,d,false);
    }
}
}
