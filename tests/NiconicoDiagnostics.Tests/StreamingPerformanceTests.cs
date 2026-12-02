using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class StreamingPerformanceTests
{
    [Fact] public async Task BoundsConcurrencyAndPreservesIndexOrder()
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var firstWave=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int active=0,max=0,started=0;
        var result=await BoundedAsync.MapAsync(12,4,async(i,token)=>
        {
            int n=Interlocked.Increment(ref active);int previous;
            do {previous=max;if(previous>=n)break;}while(Interlocked.CompareExchange(ref max,n,previous)!=previous);
            if(Interlocked.Increment(ref started)==4)firstWave.TrySetResult(true);
            try{await firstWave.Task.WaitAsync(token);await Task.Yield();return i*10;}
            finally{Interlocked.Decrement(ref active);}
        },timeout.Token);
        Assert.Equal(4,max);Assert.Equal(0,active);Assert.Equal(Enumerable.Range(0,12).Select(i=>i*10),result);
    }
    [Fact] public async Task AlreadyCancelledStartsNoRequests()
    {
        int calls=0;using var cts=new CancellationTokenSource();cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>BoundedAsync.MapAsync(100,4,(i,ct)=>{calls++;return Task.FromResult(i);},cts.Token));Assert.Equal(0,calls);
    }
    [Fact] public async Task FailureStopsRemainingWork()
    {
        int calls=0;var started=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>BoundedAsync.MapAsync(1000,4,async(i,ct)=>
        {
            if(Interlocked.Increment(ref calls)==4)started.TrySetResult(true);
            await started.Task.WaitAsync(ct);
            if(i==2)throw new InvalidOperationException();
            await Task.Delay(Timeout.Infinite,ct);return i;
        },timeout.Token));
        Assert.Equal(4,calls);
    }
    [Fact] public async Task AdjacentAudioVideoReadsReuseBothFragments()
    {
        int calls=0;using var stream=new LazyMediaStream(new long[]{1,1},i=>{calls++;return Task.FromResult(new[]{(byte)i});});var b=new byte[1];
        await stream.ReadAsync(b,0,1);await stream.ReadAsync(b,0,1);stream.Position=0;await stream.ReadAsync(b,0,1);
        Assert.Equal(2,calls);Assert.Equal(1,stream.CacheHits);Assert.Equal(0,b[0]);
    }
    [Fact] public async Task CountLimitEvictsOldestFragment()
    {
        using var stream=new LazyMediaStream(new long[]{1,1,1,1,1},i=>Task.FromResult(new[]{(byte)i}));var b=new byte[1];
        for(int i=0;i<5;i++)await stream.ReadAsync(b,0,1);
        stream.Position=0;await stream.ReadAsync(b,0,1);Assert.Equal(6,stream.LoadedFragments);
    }
    [Fact] public async Task ByteBudgetEvictsLargeFragments()
    {
        int length=5*1024*1024;using var stream=new LazyMediaStream(new long[]{length,length},i=>Task.FromResult(new byte[length]));var b=new byte[1];
        await stream.ReadAsync(b,0,1);stream.Position=length;await stream.ReadAsync(b,0,1);stream.Position=0;await stream.ReadAsync(b,0,1);
        Assert.Equal(3,stream.LoadedFragments);
    }
    [Fact] public async Task DisposalWaitsForActiveLoadBeforeClearingKeys()
    {
        int cleaned=0;var complete=new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stream=new LazyMediaStream(new long[]{1},i=>complete.Task,()=>cleaned++);
        var read=stream.ReadAsync(new byte[1],0,1);stream.Dispose();Assert.Equal(0,cleaned);
        complete.SetResult(new byte[1]);await Assert.ThrowsAsync<ObjectDisposedException>(()=>read);
        Assert.Equal(1,cleaned);stream.Dispose();Assert.Equal(1,cleaned);
    }
}

