using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class PlaybackSettingsTests
{
    [Fact] public void Preserves120CommentOptionAcrossSaveAndRestore()
    {
        var settings=PlaybackPreferences.Parse("{\"CommentLimit\":120}");
        Assert.Equal(120,settings.CommentLimit);
        Assert.Equal(120,PlaybackPreferences.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(settings)).CommentLimit);
    }
    static JArray Videos()=>JArray.Parse(@"[{'id':'low','height':360,'qualityLevel':1,'isAvailable':true},{'id':'480','height':480,'qualityLevel':2,'isAvailable':true},{'id':'720','height':720,'qualityLevel':3,'isAvailable':true},{'id':'blocked','height':720,'qualityLevel':4,'isAvailable':false},{'id':'1080','height':1080,'qualityLevel':5,'isAvailable':true}]");
    [Theory]
    [InlineData(VideoQualityPreference.Lowest,"low")]
    [InlineData(VideoQualityPreference.UpTo480p,"480")]
    [InlineData(VideoQualityPreference.UpTo720p,"720")]
    public void ChoosesAvailableQualityUnderCap(VideoQualityPreference quality,string expected)
    {Assert.Equal(expected,(string)StreamingService.SelectVideo(Videos(),quality)["id"]);}
    [Fact] public void FallsBackToLowestWhenNoVariantFits()
    {
        var videos=JArray.Parse(@"[{'id':'only','height':1080,'qualityLevel':5,'isAvailable':true}]");
        Assert.Equal("only",(string)StreamingService.SelectVideo(videos,VideoQualityPreference.UpTo480p)["id"]);
    }
    [Fact] public void SavedSettingsRoundTrip()
    {
        var value=new PlaybackPreferences{Quality=VideoQualityPreference.UpTo720p,CommentsEnabled=false,CommentLimit=80};
        var restored=PlaybackPreferences.Parse(JsonConvert.SerializeObject(value));
        Assert.Equal(value.Quality,restored.Quality);Assert.False(restored.CommentsEnabled);Assert.Equal(80,restored.CommentLimit);
    }
    [Fact] public void InvalidSavedValuesFallBackToTestedDefaults()
    {
        var restored=PlaybackPreferences.Parse("{'Quality':999,'CommentLimit':100000}");
        Assert.Equal(VideoQualityPreference.Lowest,restored.Quality);Assert.True(restored.CommentsEnabled);Assert.Equal(40,restored.CommentLimit);
    }
    [Fact] public void MissingSavedSettingsUseTestedDefaults()
    {
        var restored=PlaybackPreferences.Parse(null);
        Assert.Equal(VideoQualityPreference.Lowest,restored.Quality);Assert.Equal(40,restored.CommentLimit);Assert.True(restored.CommentsEnabled);
    }
}

