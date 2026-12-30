using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.U2D;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace Loom {
public sealed partial class Atlas {
    // Only names and IDs are embedded. Resolve the installed game's current bundle locations.
    // Keep one small, session-local render target. No source textures are written to disk.
    sealed class Figure {
        public string prefab,pose,label;
        public string[] keys;
        public int index,side;
    }
    readonly Dictionary<string,Rect> portraits=new Dictionary<string,Rect>();
    RenderTexture portraitAtlas;
    Texture2D silhouetteLight;
    Texture2D Backlight(){
        if(!silhouetteLight)silhouetteLight=Image(72,72,(x,y)=>{
            float a=Mathf.Clamp01(1-x*x-y*y);
            return new Color(1f,.835f,.59f,a*a*(3f-2f*a)*.97f);
        });
        return silhouetteLight;
    }
    IEnumerator portraitJob;
    bool figuresFinished;
    int figuresDrawn;
    void FreePortraits(){
        var work=portraitJob as IDisposable;portraitJob=null;
        if(work!=null)work.Dispose();
        if(portraitAtlas){portraitAtlas.Release();Destroy(portraitAtlas);}
        if(silhouetteLight)Destroy(silhouetteLight);silhouetteLight=null;
        portraitAtlas=null;portraits.Clear();figuresDrawn=0;figuresFinished=false;
    }
    void WarmPortraits(){
        if(figuresFinished && (!portraitAtlas || portraitAtlas.IsCreated()))return;
        try{
            if(figuresFinished)FreePortraits();
            if(portraitJob==null)portraitJob=PreparePortraits();
            if(portraitJob.MoveNext())return;
            figuresFinished=true;portraitJob=null;
        }catch(Exception e){
            FreePortraits();figuresFinished=true;Logger.LogWarning("角色图标改用游戏地图符号 "+e.GetType().Name);
        }
    }
    bool DrawPortrait(Pin p,Vector2 pt,float size,bool dull){
        Rect uvRect;
        if(p.cat!="角色" || !portraitAtlas || !portraitAtlas.IsCreated() ||
            !portraits.TryGetValue(MarkId(p)??p.id,out uvRect))return false;
        Color old=GUI.color;
        // Balador is seen as a silhouette through a screen in the game.
        if(p.n=="Last Conductor NPC" || MarkId(p)=="478912")
            GUI.DrawTexture(At(pt,size*1.46f),Backlight());
        if(dull)GUI.color=new Color(.53f,.53f,.58f,old.a*.82f);
        GUI.DrawTextureWithTexCoords(At(pt,size),portraitAtlas,uvRect,true);GUI.color=old;
        return true;
    }
    IEnumerator PreparePortraits(){
        var groups=new Dictionary<string,List<Figure>>(StringComparer.OrdinalIgnoreCase);
        int count=0;
        using(var input=typeof(Atlas).Assembly.GetManifestResourceStream("Loom.Figures")){
            if(input==null)yield break;
            using(var stream=new StreamReader(input)){
                string s;
                while((s=stream.ReadLine())!=null){
                    string[] v=s.Split('\t');if(v.Length!=5)continue;
                    List<Figure> list;
                    if(!groups.TryGetValue(v[0],out list))groups[v[0]]=list=new List<Figure>();
                    string[] poses=v[2].Split('+');
                    var keys=v[4].Split(',');
                    for(int k=0;k<poses.Length && k<2;k++)
                        list.Add(new Figure{prefab=v[1],pose=poses[k],label=v[3],keys=keys,index=count,side=poses.Length==1?0:k==0?-1:1});
                    count++;
                }
            }
        }
        yield return null;
        var addresses=new Dictionary<string,IResourceLocation>(StringComparer.OrdinalIgnoreCase);
        int walked=0;
        foreach(var loc in Addressables.ResourceLocators){
            foreach(object key in loc.Keys){
                if(++walked%512==0)yield return null;
                string name=key as string;
                if(name==null || !name.EndsWith(".bundle",StringComparison.OrdinalIgnoreCase))continue;
                int sep=name.LastIndexOf('_');
                string stem=Path.GetFileNameWithoutExtension(name);
                if(!groups.ContainsKey(stem) && sep>0)stem=Path.GetFileName(name.Substring(0,sep));
                if(!groups.ContainsKey(stem) && name.StartsWith("atlases",StringComparison.OrdinalIgnoreCase)){
                    foreach(string id in groups.Keys)if(id.EndsWith(".spriteatlas") && name.IndexOf(id,StringComparison.OrdinalIgnoreCase)>=0){stem=id;break;}
                }
                if(!groups.ContainsKey(stem) || addresses.ContainsKey(stem))continue;
                IList<IResourceLocation> urls;
                if(loc.Locate(key,typeof(IAssetBundleResource),out urls) && urls.Count>0)addresses[stem]=urls[0];
            }
        }
        if(addresses.Count==0){Logger.LogWarning("没有匹配到本版游戏的角色图集");yield break;}
        int cols=Mathf.CeilToInt(Mathf.Sqrt(count));
        int sz=cols*Math.Min(iconPixels,SystemInfo.maxTextureSize/cols);
        portraitAtlas=new RenderTexture(sz,sz,0,RenderTextureFormat.ARGB32){useMipMap=true,autoGenerateMips=false,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
        if(!portraitAtlas.Create()){Destroy(portraitAtlas);portraitAtlas=null;yield break;}
        var prev=RenderTexture.active;
        try{RenderTexture.active=portraitAtlas;GL.Clear(false,true,Color.clear);}
        finally{RenderTexture.active=prev;}
        var root=new GameObject("Loom • Portraits");
        DontDestroyOnLoad(root);root.transform.position=new Vector3(-15000,-15000,-20);
        try{
            var cam=root.AddComponent<Camera>();cam.enabled=false;cam.orthographic=true;cam.orthographicSize=cols*.5f;cam.aspect=1;
            cam.clearFlags=CameraClearFlags.Nothing;cam.allowHDR=false;cam.allowMSAA=false;cam.cullingMask=1<<5;
            cam.nearClipPlane=.1f;cam.farClipPlane=40;cam.useOcclusionCulling=false;cam.targetTexture=portraitAtlas;
            yield return null;
            foreach(var pair in groups){
                IResourceLocation address;
                if(!addresses.TryGetValue(pair.Key,out address))continue;
                var batch=FigureBundle(address,pair.Value,root,cam,cols);
                try{
                    for(;;){
                        bool more;
                        try{more=batch.MoveNext();}
                        catch(Exception ex){Logger.LogWarning("部分角色保留地图符号 "+pair.Key+" "+ex.GetType().Name);break;}
                        if(!more)break;
                        yield return null;
                    }
                }finally{var d=batch as IDisposable;if(d!=null)d.Dispose();}
                yield return null;
            }
            cam.targetTexture=null;
            Logger.LogInfo("原生角色图 "+figuresDrawn+"/"+count+"，索引 "+portraits.Count+"，纹理 "+sz+"px");
        }finally{
            if(root){root.SetActive(false);Destroy(root);}
        }
    }
    GameObject FigureCell(Figure item,Bounds box,GameObject stage,int cols){
        float span=.92f,dx=0f,dy=0f;
        if(item.side!=0){
            if(item.label=="伊娃"){
                span=Mathf.Min(.92f,.46f*box.size.y/Mathf.Max(.001f,box.size.x));
                dx=.5f*item.side*span*box.size.x/Mathf.Max(.001f,box.size.y);
            }else{
                bool large=item.label=="克鲁尔与班金" ? item.side<0:item.side>0;
                span=large?.70f:.56f;
                dx=item.side*(item.label=="送货员蒂普与皮尔"?.157f:.189f);
                dy=large?.035f:-.086f;
                span=Mathf.Min(span,(.47f-Mathf.Abs(dx))*2f*Mathf.Max(box.size.x,box.size.y)/Mathf.Max(box.size.x,.001f));
            }
        }
        float scale=span/Mathf.Max(.001f,Mathf.Max(box.size.x,box.size.y));
        var go=new GameObject(item.label);go.layer=5;go.transform.SetParent(stage.transform,false);
        go.transform.localScale=Vector3.one*scale;
        go.transform.localPosition=new Vector3(item.index%cols+.5f-cols*.5f+dx,item.index/cols+.5f-cols*.5f+dy,20-item.side*.01f)-box.center*scale;
        return go;
    }
    IEnumerator FigureBundle(IResourceLocation address,List<Figure> list,GameObject root,Camera cam,int cols){
        var held=Addressables.ResourceManager.ProvideResource<IAssetBundleResource>(address);
        var scratch=new List<Mesh>();var clones=new List<Sprite>();var drawn=new List<Figure>();GameObject stage=null;
        try{
            while(!held.IsDone)yield return null;
            if(held.Result==null)yield break;
            var bundle=held.Result.GetAssetBundle();if(!bundle)yield break;
            stage=new GameObject("Cast");stage.transform.SetParent(root.transform,false);
            foreach(var selection in list.GroupBy(z=>z.prefab)){
                if(selection.Key.EndsWith(".spriteatlas",StringComparison.OrdinalIgnoreCase)){
                    var request=bundle.LoadAssetAsync<SpriteAtlas>(selection.Key);
                    while(!request.isDone)yield return null;
                    var atlas=request.asset as SpriteAtlas;
                    if(!atlas)continue;
                    foreach(var item in selection){
                        var sprite=atlas.GetSprite(item.pose);
                        if(!sprite)continue;
                        clones.Add(sprite);
                        var node=FigureCell(item,sprite.bounds,stage,cols);
                        node.AddComponent<SpriteRenderer>().sprite=sprite;
                        drawn.Add(item);
                    }
                    yield return null;
                    continue;
                }
                var req=bundle.LoadAssetAsync<GameObject>(selection.Key);
                while(!req.isDone)yield return null;
                var prefab=req.asset as GameObject;
                var data=prefab?prefab.GetComponent<tk2dSpriteCollectionData>():null;
                if(!data || data.spriteDefinitions==null)continue;
                foreach(var item in selection){
                    var def=data.spriteDefinitions.FirstOrDefault(d=>d!=null && d.name==item.pose);
                    if(def==null || def.positions==null || def.positions.Length<3 || def.uvs==null || def.indices==null)continue;
                    var material=def.materialInst?def.materialInst:def.material;
                    if(!material || !material.mainTexture)continue;
                    var mesh=new Mesh();scratch.Add(mesh);mesh.vertices=def.positions;mesh.uv=def.uvs;mesh.triangles=def.indices;
                    mesh.colors32=Enumerable.Repeat(new Color32(255,255,255,255),def.positions.Length).ToArray();
                    mesh.RecalculateBounds();var box=mesh.bounds;
                    var go=FigureCell(item,box,stage,cols);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;
                    drawn.Add(item);
                }
                yield return null;
            }
            if(drawn.Count>0){
                cam.Render();portraitAtlas.GenerateMips();
                var cells=new HashSet<int>();
                foreach(var item in drawn){
                    if(!cells.Add(item.index))continue;
                    var cell=new Rect((item.index%cols+.012f)/cols,(item.index/cols+.012f)/cols,.976f/cols,.976f/cols);
                    foreach(string key in item.keys)portraits[key]=cell;
                    figuresDrawn++;
                }
            }
        }finally{
            if(stage){stage.SetActive(false);Destroy(stage);}
            foreach(var m in scratch)if(m)Destroy(m);
            foreach(var sprite in clones)if(sprite)Destroy(sprite);
            if(held.IsValid())Addressables.Release(held);
        }
    }
}
}
