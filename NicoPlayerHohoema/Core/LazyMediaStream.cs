using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
namespace NiconicoDiagnostics.Core
{
    // A seekable virtual MP4 whose fragments are fetched only when the reader requests them.
    public sealed class LazyMediaStream : Stream
    {
        readonly long[] offsets;readonly Func<int,Task<MediaStreamFragment>> load; readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        readonly Action cleanup;
        readonly Dictionary<int,MediaStreamFragment> cache=new Dictionary<int,MediaStreamFragment>();
        readonly LinkedList<int> recency=new LinkedList<int>();long cacheBytes;
        long position;volatile bool disposed;int cleaned;
        public long CacheHits {get;private set;}
        public long LoadedFragments {get;private set;}
        public LazyMediaStream(long[] lengths, Func<int, Task<byte[]>> load, Action cleanup = null)
            : this(lengths, async index => new MediaStreamFragment(await load(index).ConfigureAwait(false)), cleanup) { }
        public static LazyMediaStream CreateSparse(long[] lengths, Func<int, Task<MediaStreamFragment>> load, Action cleanup = null)
        {
            return new LazyMediaStream(lengths, load, cleanup);
        }
        LazyMediaStream(long[] lengths, Func<int, Task<MediaStreamFragment>> load, Action cleanup)
        {
            this.cleanup=cleanup;this.load=load;offsets=new long[lengths.Length+1];
            for(int i=0;i<lengths.Length;i++){if(lengths[i]<=0)throw new ArgumentOutOfRangeException(nameof(lengths));offsets[i+1]=checked(offsets[i]+lengths[i]);}
        }
        public override bool CanRead=>!disposed;public override bool CanSeek=>!disposed;public override bool CanWrite=>false;
        public override long Length=>offsets[offsets.Length-1];
        public override long Position {get=>position;set=>Seek(value,SeekOrigin.Begin);}
        public override async Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)
        {
            if(buffer==null)throw new ArgumentNullException(nameof(buffer));if(offset<0||count<0||offset>buffer.Length-count)throw new ArgumentOutOfRangeException();
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if(disposed)throw new ObjectDisposedException(nameof(LazyMediaStream));
                if(count==0||position>=Length)return 0;
                int index=Array.BinarySearch(offsets,position);if(index<0)index=~index-1;
                MediaStreamFragment data;
                if(!cache.TryGetValue(index,out data))
                {
                    data=await load(index).ConfigureAwait(false);
                    if(disposed)throw new ObjectDisposedException(nameof(LazyMediaStream));
                    token.ThrowIfCancellationRequested();
                    if((long)data.Length!=offsets[index+1]-offsets[index])throw new FormatException("Fragment length mismatch.");
                    LoadedFragments++;cache.Add(index,data);cacheBytes+=data.MemoryLength;recency.AddLast(index);
                    // Keep at most four fragments / 8 MiB; one larger current fragment is allowed.
                    while(cache.Count>1&&(cache.Count>4||cacheBytes>8*1024*1024))
                    {int old=recency.First.Value;recency.RemoveFirst();cacheBytes-=cache[old].MemoryLength;cache.Remove(old);}
                }
                else {CacheHits++;recency.Remove(index);recency.AddLast(index);}
                long start=position-offsets[index];int read=(int)Math.Min(count,data.Length-start);
                data.CopyTo(buffer,offset,start,read);position+=read;return read;
            }
            finally {try{if(disposed)Cleanup();}finally{gate.Release();}}
        }
        public override int Read(byte[] buffer,int offset,int count)=>ReadAsync(buffer,offset,count,CancellationToken.None).GetAwaiter().GetResult();
        public override long Seek(long offset,SeekOrigin origin)
        {
            long next=checked((origin==SeekOrigin.Begin?0:origin==SeekOrigin.Current?position:Length)+offset);
            if(next<0)throw new IOException("Negative seek.");return position=next;
        }
        public override void Flush(){}public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
        void Cleanup()
        {
            if(Interlocked.Exchange(ref cleaned,1)!=0)return;
            cache.Clear();recency.Clear();cacheBytes=0;cleanup?.Invoke();
            System.Diagnostics.Debug.WriteLine("Stream cache: hits="+CacheHits+" loadedFragments="+LoadedFragments);
        }
        protected override void Dispose(bool disposing)
        {
            disposed=true;
            if(gate.Wait(0)){try{Cleanup();}finally{gate.Release();}}
            base.Dispose(disposing);
        }
    }
}




