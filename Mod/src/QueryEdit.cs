using System;
using System.Globalization;

namespace Loom {
// IMGUI is drawn only on Repaint. Keep the committed string separate from the live IME
// candidate, with the caret at a text-element boundary in the UTF-16 string.
internal sealed class QueryEdit {
    internal string Value{get;private set;}
    internal int Caret{get;private set;}
    int direction;
    float again;
    internal QueryEdit(){Set("");}
    internal void Set(string value){
        Value=value??"";Caret=Value.Length;ResetRepeat();
    }
    internal void ResetRepeat(){direction=0;}
    internal void Place(int at){
        Caret=0;
        foreach(int i in StringInfo.ParseCombiningCharacters(Value)){
            if(i>at)break;
            Caret=i;
        }
        if(at>=Value.Length)Caret=Value.Length;
        ResetRepeat();
    }
    int Previous(){
        int before=0;
        foreach(int i in StringInfo.ParseCombiningCharacters(Value)){
            if(i>=Caret)break;
            before=i;
        }
        return before;
    }
    int Next(){
        if(Caret==Value.Length)return Caret;
        return Caret+StringInfo.GetNextTextElement(Value,Caret).Length;
    }
    internal bool Move(int step,bool pressed,float time){
        if(step==0){ResetRepeat();return false;}
        if(!pressed && step==direction && time<again)return false;
        again=time+(pressed || step!=direction?.33f:.062f);direction=step;
        Caret=step<0?Previous():Next();return true;
    }
    internal void Erase(bool forward){
        int start=forward?Caret:Previous(),end=forward?Next():Caret;
        if(end!=start){Value=Value.Remove(start,end-start);Caret=start;}
    }
    internal void Type(string input){
        if(string.IsNullOrEmpty(input))return;
        var parts=StringInfo.GetTextElementEnumerator(input);
        while(parts.MoveNext()){
            string token=parts.GetTextElement();
            if(token=="\b"){Erase(false);continue;}
            if(char.IsControl(token[0]) || (token.Length==1 && char.IsSurrogate(token[0])) || Value.Length+token.Length>32)continue;
            Value=Value.Insert(Caret,token);Caret+=token.Length;
            // A combining mark following the insertion can now be part of the new character.
            if(Caret<Value.Length){
                int start=Previous();
                Caret=start+StringInfo.GetNextTextElement(Value,start).Length;
            }
        }
    }
}
}
