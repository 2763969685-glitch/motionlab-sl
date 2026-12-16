using System;
using Hints;

// Use SL's own text parameters as a tiny dictionary. Players keep their
// original key slots. No custom packets, shared client state or decoder.
internal sealed class HintWire {
    static readonly string[] tokens={
        "<voffset=","</voffset>\n","</color>","████","<size=9><mspace=9>","</mspace></size>"
    };
    readonly HintParameter[] plain,meters;
    readonly string[] slots=new string[tokens.Length];
    readonly int[] costs=new int[tokens.Length];
    internal HintWire(HintParameter[] keys=null){
        int n=keys?.Length??0;
        meters=new HintParameter[n+tokens.Length];
        if(n!=0)Array.Copy(keys,meters,n);
        int cost=0;
        for(int i=0;i<tokens.Length;i++){
            meters[n+i]=new StringHintParameter(tokens[i]);
            slots[i]="{"+(n+i)+"}";
            cost+=System.Text.Encoding.UTF8.GetByteCount(tokens[i])+6;
            costs[i]=cost;
        }
        plain=new HintParameter[n+3];
        Array.Copy(meters,plain,plain.Length);
    }
    internal bool Pack(string text,out string format,out HintParameter[] args){
        format=text;
        bool bars=text.Contains(tokens[4]);
        int count=bars?tokens.Length:3;
        args=bars?meters:plain;
        if(text.Length<300 || !text.Contains(tokens[0]))return false;
        for(int i=0;i<count;i++)format=format.Replace(tokens[i],slots[i]);
        // UTF-16 length underestimates the byte saving on the block glyphs.
        return text.Length-format.Length>costs[count-1];
    }
}
