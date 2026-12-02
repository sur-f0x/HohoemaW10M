using System;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Xunit;
public class PlaybackPositionTests
{
    [Fact] public void ResumesMiddleButNotStartEndOrInvalidTimes()
    {
        Assert.Equal(30,PlaybackPositions.ResumeTarget(30,120));Assert.Equal(0,PlaybackPositions.ResumeTarget(3,120));
        Assert.Equal(0,PlaybackPositions.ResumeTarget(115,120));Assert.Equal(0,PlaybackPositions.ResumeTarget(120,120));
        Assert.Equal(0,PlaybackPositions.ResumeTarget(double.NaN,120));Assert.Equal(0,PlaybackPositions.ResumeTarget(double.PositiveInfinity,120));Assert.Equal(0,PlaybackPositions.ResumeTarget(30,0));
    }
    [Fact] public void UpdatingOneVideoDoesNotChangeAnotherAndRestartClearsOnlyOne()
    {
        var positions=PlaybackPositions.Parse(null);var now=DateTimeOffset.UtcNow;
        positions.Record("sm9",30,120,now);positions.Record("sm10",60,120,now);
        positions.Record("sm9",45,120,now);Assert.Equal(45,positions.Get("sm9"));Assert.Equal(60,positions.Get("sm10"));
        positions.Record("sm9",0,120,now);Assert.Equal(0,positions.Get("sm9"));Assert.Equal(60,positions.Get("sm10"));
    }
    [Fact] public void CompletionRemovesPriorResumePosition()
    {
        var positions=PlaybackPositions.Parse(null);positions.Record("sm9",30,120,DateTimeOffset.UtcNow);
        positions.Record("sm9",120,120,DateTimeOffset.UtcNow);Assert.Equal(0,positions.Get("sm9"));
    }
    [Fact] public void PersistsOnlyPositionMetadataAndSurvivesRoundTrip()
    {
        var positions=PlaybackPositions.Parse(@"[{'Id':'sm9','Seconds':32,'UpdatedAt':'2026-11-06T12:00:00Z','Cookie':'secret','Url':'secret'}]");
        Assert.Equal(32,PlaybackPositions.Parse(positions.ToJson()).Get("sm9"));Assert.DoesNotContain("secret",positions.ToJson());
        Assert.Equal(3,((JObject)JArray.Parse(positions.ToJson())[0]).Count);
    }
    [Fact] public void KeepsLatestHundredPositions()
    {
        var positions=PlaybackPositions.Parse(null);for(int i=1;i<=101;i++)positions.Record("sm"+i,30,120,DateTimeOffset.UtcNow);
        Assert.Equal(0,positions.Get("sm1"));Assert.Equal(30,positions.Get("sm101"));Assert.Equal(100,JArray.Parse(positions.ToJson()).Count);
    }
    [Fact] public void InvalidSavedIdsAndDuplicatePositionsAreFiltered()
    {
        var positions=PlaybackPositions.Parse(@"[{'Id':'sm9','Seconds':30,'UpdatedAt':'2026-11-06T12:00:00Z'},{'Id':'sm9','Seconds':20,'UpdatedAt':'2026-11-05T12:00:00Z'},{'Id':'http://invalid','Seconds':20}]");
        Assert.Equal(30,positions.Get("sm9"));Assert.Single(JArray.Parse(positions.ToJson()));
        Assert.Throws<ArgumentException>(()=>positions.Record("bad",30,120,DateTimeOffset.UtcNow));
    }
    [Fact] public void OlderSettingsGainResumeDefaultAndExplicitOffIsPreserved()
    {
        Assert.True(PlaybackPreferences.Parse("{'CommentsEnabled':false}").ResumePlayback);
        Assert.False(PlaybackPreferences.Parse("{'ResumePlayback':false}").ResumePlayback);
    }
}
