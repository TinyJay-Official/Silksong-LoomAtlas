using System;
using BepInEx.Configuration;
using UnityEngine;
namespace Loom {
    // ConfigurationManager reads these optional fields by name, without a DLL dependency.
    internal sealed class ConfigurationManagerAttributes {
        public int? Order;
        public string DispName;
        public Action<ConfigEntryBase> CustomDrawer;
    }
    public sealed partial class Atlas {
        GUIStyle choiceStyle;
        void DrawMapMode(ConfigEntryBase setting){
            var value=(ConfigEntry<bool>)setting;
            if(choiceStyle==null)choiceStyle=new GUIStyle(GUIStyle.none){
                font=font,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,
                clipping=TextClipping.Clip,wordWrap=false
            };
            var box=GUILayoutUtility.GetRect(1,27,GUILayout.MinWidth(108),GUILayout.ExpandWidth(true));
            float width=(box.width-4)*.5f;
            choiceStyle.fontSize=Mathf.Clamp((int)((width-5)*.25f),11,14);
            for(int i=0;i<2;i++){
                bool select=i==0,active=value.Value==select;
                var cell=new Rect(box.x+i*(width+4),box.y+1,width,box.height-2);
                RectFill(cell,active?sun:cell.Contains(Event.current.mousePosition)?line:pane);
                choiceStyle.normal.textColor=choiceStyle.hover.textColor=choiceStyle.active.textColor=active?ink:cream;
                if(GUI.Button(cell,select?"探索模式":"全图模式",choiceStyle) && !active)value.Value=select;
            }
        }
    }
}
