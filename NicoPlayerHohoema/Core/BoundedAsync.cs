using System;
using System.Threading;
using System.Threading.Tasks;
namespace NiconicoDiagnostics.Core
{
    public static class BoundedAsync
    {
        public static async Task<T[]> MapAsync<T>(int count,int concurrency,Func<int,CancellationToken,Task<T>> operation,CancellationToken token)
        {
            if(count<0||concurrency<1)throw new ArgumentOutOfRangeException();
            if(operation==null)throw new ArgumentNullException(nameof(operation));
            token.ThrowIfCancellationRequested();
            var result=new T[count];int next=-1;
            using(var stop=CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Func<Task> worker=async()=>
                {
                    try
                    {
                        while(true)
                        {
                            stop.Token.ThrowIfCancellationRequested();int index=Interlocked.Increment(ref next);
                            if(index>=count)return;
                            result[index]=await operation(index,stop.Token).ConfigureAwait(false);
                        }
                    }
                    catch {stop.Cancel();throw;}
                };
                var workers=new Task[Math.Min(count,concurrency)];
                for(int i=0;i<workers.Length;i++)workers[i]=worker();
                await Task.WhenAll(workers).ConfigureAwait(false);
            }
            return result;
        }
    }
}
