using System.Collections.Generic;
namespace RoadStyleIntoKorea {
    // Automatic road requests rotate until native lanes are ready. A retry
    // must reuse a free slot, even when the first load filled every slot.
    internal sealed class RoadWaitQueue<T> where T:unmanaged
    {
        T[] items=System.Array.Empty<T>();
        int head;
        internal int Count {get;private set;}
        internal void Reserve(int minimum){
            if(minimum<=items.Length)return;
            int size=System.Math.Max(minimum,System.Math.Max(4,items.Length*2));
            var next=new T[size];
            int first=System.Math.Min(Count,items.Length-head);
            if(first>0)System.Array.Copy(items,head,next,0,first);
            if(first<Count)System.Array.Copy(items,0,next,first,Count-first);
            head=0;items=next;
        }
        internal void Enqueue(T value){
            if(Count==items.Length)Reserve(Count+1);
            int index=head+Count;
            items[index<items.Length?index:index-items.Length]=value;
            Count++;
        }
        internal T Peek(){
            if(Count==0)throw new System.InvalidOperationException();
            return items[head];
        }
        internal T Dequeue(){
            var result=Peek();
            if(++head==items.Length)head=0;
            Count--;return result;
        }
        internal void Clear(){Count=head=0;}
    }

    internal sealed class WorkQueue<T>
    {
        readonly List<T> items=new List<T>();int head;
        internal int Count=>items.Count-head;
        internal void Enqueue(T item)=>items.Add(item);
        internal T Peek()=>items[head];
        internal T At(int index)=>items[head+index];
        internal void ReserveAdditional(int count){
            if(count>items.Capacity-items.Count)items.Capacity=items.Count+count;
        }
        internal void UpdateHead(T item)=>items[head]=item;
        internal void Promote(HashSet<T> priority){
            if(priority.Count==0||Count<2)return;
            var ordered=new List<T>();for(int i=head;i<items.Count;i++)if(priority.Contains(items[i]))ordered.Add(items[i]);
            for(int i=head;i<items.Count;i++)if(!priority.Contains(items[i]))ordered.Add(items[i]);
            items.Clear();items.AddRange(ordered);head=0;
        }
        internal T Dequeue(){
            var value=items[head];items[head++]=default(T);
            if(head==items.Count)Clear();
            else if(head>=1024&&head>=Count){items.RemoveRange(0,head);head=0;}
            return value;
        }
        internal void Clear(){items.Clear();head=0;}
    }
}
