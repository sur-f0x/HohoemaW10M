using System;
using System.IO;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
using Newtonsoft.Json.Linq;
public class StreamingTests
{
    [Fact] public async Task FetchesOnlyRequestedFragmentsAndSupportsSeek()
    {
        int calls=0;
        using var stream=new LazyMediaStream(new long[]{3,2},i=>{calls++;return Task.FromResult(i==0?new byte[]{1,2,3}:new byte[]{4,5});});
        Assert.Equal(0,calls);var buffer=new byte[3];
        Assert.Equal(3,await stream.ReadAsync(buffer,0,3));Assert.Equal(new byte[]{1,2,3},buffer);Assert.Equal(1,calls);
        stream.Seek(4,SeekOrigin.Begin);Assert.Equal(1,await stream.ReadAsync(buffer,0,3));Assert.Equal(5,buffer[0]);Assert.Equal(2,calls);
        Assert.Equal(0,await stream.ReadAsync(buffer,0,3));
    }
    [Fact] public async Task RejectsChangedRemoteLengths()
    {
        using var stream=new LazyMediaStream(new long[]{3},i=>Task.FromResult(new byte[2]));
        await Assert.ThrowsAsync<FormatException>(()=>stream.ReadAsync(new byte[3],0,3));
    }
    [Fact] public void CommentAdapterPreservesTimingAndCommands()
    {
        var comments=CommentService.Parse(JObject.Parse(@"{'data':{'threads':[{'comments':[{'no':2,'vposMs':1250,'body':'test','commands':['ue','red']},{'no':1,'vposMs':0,'body':'start'}]}]}}"));
        Assert.Equal("start",comments[0].Body);Assert.Equal(1250,comments[1].PositionMilliseconds);Assert.Equal(new[]{"ue","red"},comments[1].Commands);
    }
}
