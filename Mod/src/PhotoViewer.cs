using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Key=InControl.InputControlType;
namespace Loom {
public sealed partial class Atlas {
    readonly PhotoCatalog guideLibrary=new PhotoCatalog();
    List<PhotoCatalog.Photo> photos=new List<PhotoCatalog.Photo>();
    int page;
    UnityWebRequest localPhoto;
    string loadedPhoto;
    Texture2D previousStill;
    string previousPath;
    bool? localRing;
    Texture2D ringDashes;
    static string MissingScene(Pin p){
        if(p==null || p.mark==null)return PhotoCatalog.Unavailable;
        switch(p.mark.id){
            case "479363":return "结局条件，请在成就页核对";
            case "481030":case "481029":case "481041":case "481031":case "481033":
            case "481034":case "481035":case "481036":case "481038":case "481039":
                return "累计成就，没有单一取景点";
            case "481043":return "随旅团迁营，暂无对应实景图";
            case "1116990":case "1121956":case "1117083":return "暂无蓝血船长决战区实景图";
        }
        return PhotoCatalog.Unavailable;
    }
    bool AreaPhoto{
        get{
            if(!HasRing)return false;
            string label=photos[page].label??"";
            return label.Contains("附近") || label.Contains("区域") || label.Contains("出没")
                || label.Contains("战斗") || label.Contains("场景") || label.Contains("入口") || label.Contains("范围");
        }
    }
    Texture2D PhotoRing(bool area){
        if(!area)return Edge();
        if(!ringDashes)ringDashes=Image(96,96,(x,y)=>{
            float d=Mathf.Abs(x*x+y*y-.884f);
            return Feather(d<.10f && Mathf.Cos(12*Mathf.Atan2(y,x))>-.24f?1.7f-17*d:0);
        });
        return ringDashes;
    }
    bool RingVisible{get{return localRing??photoMarks.Value;}}
    bool HasRing{get{return IsPhoto && !photos[page].personal && !(photos[page].label??"").StartsWith("参考·",StringComparison.Ordinal);}}
    bool HasGallery{get{return photos.Count>0;}}
    bool IsPhoto{get{return HasGallery && page>=0 && page<photos.Count;}}
    Pin galleryOwner,previewFocus;
    float previewAt;
    List<PhotoCatalog.Photo> PhotosFor(Pin p){
        var result=guideLibrary.For(p.id,CampPhoto(p),Path.Combine(user,"images"));
        if(pd==null)return result;
        string id=MarkId(p);string prefer=PhotoCatalog.Stage(id,pd.blackThreadWorld,p==festivalQuest && Festival(pd) && pd.FleaGamesStarted);
        if(p==churchKeeper || p==churchSoul)prefer=graveSide?"墓地侧·":"教堂侧·";
        if(p==aspidBerry)prefer=pd.blackThreadWorld?"第三幕·":"前两幕·";
        if(id=="479435")prefer=p.key=="aqueduct_05_pre"?"迁营前·":p.key=="aqueduct_05_festival"?"赛场·":"营地·";
        if(id=="476892")prefer=pd.blackThreadWorld?"第三幕·":"营地·";
        if(p==festivalLeader)prefer=!Festival(pd)?"营地·":pd.FleaGamesStarted?"赛场·":"开幕·";
        if(p==festivalVog || p==festivalKratt || p==festivalGrishkin){
            if(Festival(pd))prefer="赛场·";
            else result.RemoveAll(q=>!q.personal && (q.label??"").StartsWith("赛场·",StringComparison.Ordinal));
        }
        PhotoCatalog.Prefer(result,prefer);
        return result;
    }
    // Never open a file from OnGUI. Fast scrolling only schedules the final selection.
    void PreviewTick(){
        if(detail!=null){previewFocus=null;return;}
        Pin p=finding?InspectionPin():null;
        if(p!=previewFocus){previewFocus=p;previewAt=now+.10f;}
        if(galleryOwner!=p && galleryOwner!=null)ReleaseGallery();
        if(p!=null && galleryOwner!=p && now>=previewAt)OpenGallery(p);
        else if(p!=null && galleryOwner==p && HasGallery && page!=0)SelectPage(0);
    }
    bool PreviewHasGallery(Pin p){return p!=null && p==galleryOwner && HasGallery;}
    string PhotoCaption{
        get{return !HasGallery?PhotoCatalog.Unavailable:IsPhoto?(photos[page].personal?"个人截图":(photos[page].label??"实景攻略"))+"   "+(page+1)+" / "+photos.Count:(wideGuide?"房间全景":"目标附近");}
    }
    void LoadPhotoIndex(){
        try{
            guideLibrary.Read(Path.Combine(folder,"guide-photos.tsv"));
            Logger.LogInfo("本地实景图索引 "+guideLibrary.byPlacement.Count+" 个点位，实景关联 "+guideLibrary.frames+" 条");
        }catch(Exception e){Logger.LogWarning("本机图库索引不可用，保留定位图。"+e.GetType().Name);}
    }
    void StopPhoto(){
        if(localPhoto==null)return;
        var pending=localPhoto;localPhoto=null;
        try{if(!pending.isDone)pending.Abort();pending.Dispose();}catch(Exception e){Logger.LogWarning(e.GetType().Name);}
    }
    void ReleaseGallery(){
        StopPhoto();
        if(guideImage)Destroy(guideImage);
        if(previousStill)Destroy(previousStill);
        previousStill=null;previousPath=null;localRing=null;
        guideImage=null;loadedPhoto=null;galleryOwner=null;
        photos.Clear();page=0;largePhoto=false;wideGuide=false;
        reading=null;readLines.Clear();notePage=0;
    }
    void OpenGallery(Pin pin){
        if(pin!=null && pin==galleryOwner){
            if(HasGallery && page!=0)SelectPage(0);
            return;
        }
        ReleaseGallery();galleryOwner=pin;
        try{
            photos=PhotosFor(pin);
            if(HasGallery)SelectPage(0);
        }catch(Exception e){ReleaseGallery();galleryOwner=pin;Logger.LogWarning("无法打开本地点位图。"+e.GetType().Name);}
    }
    void SelectPage(int index){
        StopPhoto();
        if(!HasGallery){ReleaseGallery();return;}
        page=index;
        wideGuide=page>photos.Count;
        if(!IsPhoto)return;
        string path=photos[page].path;
        if(guideImage && loadedPhoto==path)return;
        var cached=previousPath==path?previousStill:null;
        if(previousStill && !cached)Destroy(previousStill);
        previousStill=null;previousPath=null;
        if(guideImage){
            if(mapPixels>3072 && guideImage.width<=1440 && guideImage.height<=900){
                previousStill=guideImage;previousPath=loadedPhoto;
            }else Destroy(guideImage);
        }
        guideImage=null;loadedPhoto=null;
        if(cached){guideImage=cached;loadedPhoto=path;return;}
        try{
            // A local file URI lets Unity decode the large screenshot asynchronously.
            Uri uri=new Uri(Path.GetFullPath(path));
            if(!uri.IsFile || uri.IsUnc || uri.Host.Length!=0)throw new IOException("只读取本机文件");
            localPhoto=UnityWebRequestTexture.GetTexture(uri.AbsoluteUri,true);
            localPhoto.redirectLimit=0;
            localPhoto.SendWebRequest();
        }catch(Exception){StopPhoto();CompletePhoto(null);}
    }
    void PollPhoto(){
        PreviewTick();
        if(localPhoto==null)return;
        Texture2D result=null;
        try{
            if(!localPhoto.isDone)return;
            if(localPhoto.result==UnityWebRequest.Result.Success)result=DownloadHandlerTexture.GetContent(localPhoto);
        }catch(Exception e){Logger.LogWarning(e.GetType().Name);}
        StopPhoto();CompletePhoto(result);
    }
    void CompletePhoto(Texture2D texture){
        if(!IsPhoto){if(texture)Destroy(texture);return;}
        string path=photos[page].path;
        if(!texture){
            // LoadImage detects the image by its bytes, including JPEGs with a .png suffix.
            try{
                if(!PhotoCatalog.Exists(path))throw new IOException("文件不存在或大小异常");
                texture=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(!texture.LoadImage(File.ReadAllBytes(path),true))throw new IOException("图片格式异常");
            }catch(Exception e){
                if(texture)Destroy(texture);
                Logger.LogWarning("跳过无法读取的本地图 "+e.GetType().Name);
                PhotoCatalog.Reject(photos,page);largePhoto=false;
                if(HasGallery)SelectPage(Math.Min(page,photos.Count-1));
                else{page=0;wideGuide=false;}
                return;
            }
        }
        guideImage=texture;loadedPhoto=path;
    }
    bool PageTurn(float wheel){
        if(!HasGallery)return false;
        int step=wheel>0||Down(Key.DPadUp)||Press(KeyCode.UpArrow)?-1:
            wheel<0||Down(Key.DPadDown)||Press(KeyCode.DownArrow)||Press(KeyCode.Tab)?1:0;
        if(step==0)return false;
        int next=PhotoCatalog.Next(page,step,photos.Count,false);
        if(next!=page)SelectPage(next);
        return true;
    }
    void DrawGallery(Pin p,Rect frame){
        if(!HasGallery)return;
        if(!IsPhoto){Sketch(p,frame);return;}
        RectFill(frame,ink);
        if(guideImage)DrawStill(frame);
        else Text(frame,"正在读取本机图片…",16,fade,TextAnchor.MiddleCenter);
    }
    void DrawStill(Rect frame){
        GUI.DrawTexture(frame,guideImage,ScaleMode.ScaleToFit);
        if(!RingVisible || !HasRing || loadedPhoto!=photos[page].path)return;
        PhotoCatalog.Photo shot=photos[page];
        float scale=Mathf.Min(frame.width/guideImage.width,frame.height/guideImage.height);
        float w=guideImage.width*scale,h=guideImage.height*scale;
        Vector2 pt=frame.center+new Vector2((shot.x-.5f)*w,(shot.y-.5f)*h);
        bool area=AreaPhoto;
        float r=Mathf.Min(Mathf.Clamp(w*(area?.052f:.032f),area?14:10,area?52:36),Mathf.Min(Mathf.Min(shot.x,1-shot.x)*w,Mathf.Min(shot.y,1-shot.y)*h)-2);
        if(r<4)return;
        Color fog=new Color(.035f,.025f,.055f,.91f);
        var ring=PhotoRing(area);
        Tint(ring,At(pt,2*r+2.5f),fog);Tint(ring,At(pt,2*r-2.5f),fog);
        Tint(ring,At(pt,2*r),area?sun:new Color(1,.97f,.86f,.93f));
        if(area)return;
        float y=pt.y-r-5;
        if(y>frame.center.y-h*.5f+6){Gem(pt.x,y,12,fog,true);Gem(pt.x,y,8,sun,true);}
    }
    Rect PhotoButton(int number){
        return new Rect(W-663+number*158,H-65,151,47);
    }
    void ReadLargePhoto(Vector2 m,bool down,bool ok,float wheel){
        if(!HasGallery || ok){largePhoto=false;return;}
        bool before=down&&PhotoButton(0).Contains(m);
        bool after=down&&PhotoButton(1).Contains(m);
        if(HasRing && (Down(Key.Action3)||Press(KeyCode.Space)||down&&PhotoButton(2).Contains(m))){
            localRing=!RingVisible;return;
        }
        if(before||after||Press(KeyCode.LeftArrow)||Press(KeyCode.RightArrow)||Down(Key.DPadLeft)||Down(Key.DPadRight)){
            int dir=before||Press(KeyCode.LeftArrow)||Down(Key.DPadLeft)?-1:1;
            SelectPage(PhotoCatalog.Next(page,dir,photos.Count,false));return;
        }
        if(down){if(!PhotoButton(2).Contains(m))largePhoto=false;return;}
        PageTurn(wheel);
    }
    void FullGallery(){
        if(!HasGallery){largePhoto=false;return;}
        RectFill(new Rect(0,0,W,H),new Color(.02f,.03f,.04f,.96f));
        var frame=new Rect(40,29,W-80,H-100);
        if(!IsPhoto && detail!=null){
            float dw=Mathf.Min(frame.width,frame.height*984f/480f),dh=dw*480f/984f;
            Sketch(detail,new Rect((W-dw)*.5f,frame.y+(frame.height-dh)*.5f,dw,dh));
        }else if(guideImage)DrawStill(frame);
        else Text(frame,"正在读取本机图片…",18,fade,TextAnchor.MiddleCenter);
        string caption=PhotoCaption;
        string more=IsPhoto?(HasRing?((AreaPhoto&&RingVisible?"虚线圈指示大致范围    ":"")+(photos[page].label.Contains("照明")?"取景时调整了暗区遮挡    ":"")+"角色与物品会随进度变化"):""):"金色为目标与地面，青色为出口";
        if(detail!=null)caption=ShortText(detail.text,12)+"    ·    "+caption;
        Text(new Rect(47,H-74,W-736,33),caption,20,cream,TextAnchor.MiddleLeft,true);
        Text(new Rect(48,H-40,W-736,26),more,15,fade,TextAnchor.MiddleLeft);
        Tag(PhotoButton(0),padMode?"← 上一张":"←  上一张");
        Tag(PhotoButton(1),padMode?"→ 下一张":"→  下一张");
        Tag(PhotoButton(2),HasRing?((padMode?"X ":"空格 ")+(RingVisible?"隐藏圈":"显示圈")):"无定位圈",HasRing&&RingVisible,HasRing);
        Tag(PhotoButton(3),padMode?"B  返回":"Esc  返回");
    }
}
}
