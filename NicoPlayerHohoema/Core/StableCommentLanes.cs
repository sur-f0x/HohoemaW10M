using System;
using System.Collections.Generic;
namespace NiconicoDiagnostics.Core
{
    // A comment owns its lane until released; other comments ending never repack it.
    public sealed class StableCommentLanes<T>
    {
        readonly Dictionary<T,int> assigned=new Dictionary<T,int>();
        int count=1;
        public void SetLaneCount(int value)
        {
            if(value<1)throw new ArgumentOutOfRangeException(nameof(value));
            if(count!=value){count=value;assigned.Clear();}
        }
        public int GetOrAssign(T comment,bool fromBottom=false)
        {
            int existing;if(assigned.TryGetValue(comment,out existing))return existing;
            var usage=new int[count];foreach(int lane in assigned.Values)usage[lane]++;
            int selected=fromBottom?count-1:0;
            for(int i=0;i<count;i++)
            {
                int lane=fromBottom?count-i-1:i;
                if(usage[lane]<usage[selected])selected=lane;
            }
            assigned.Add(comment,selected);return selected;
        }
        public void Release(T comment){assigned.Remove(comment);}
        public void Clear(){assigned.Clear();}
    }
}
