using System;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class SavedVideoTests
{
    [Fact] public void AddingSameIdUpdatesTitleWithoutDuplicateOrDateChange()
    {
        var collection=SavedVideoCollection.Parse(null);var date=DateTimeOffset.UtcNow;
        collection.Add("sm9","old",date);collection.Add("sm9","updated",date.AddDays(1));
        Assert.Single(collection.Items);Assert.Equal("updated",collection.Items[0].Title);Assert.Equal(date,collection.Items[0].AddedAt);
    }
    [Fact] public void RoundTripIncludesOnlySafePersistedFields()
    {
        var collection=SavedVideoCollection.Parse(@"[{'Id':'sm9','Title':'test','AddedAt':'2026-11-06T12:00:00+09:00','ContentUri':'secret','Cookie':'secret','Thumbnail':'secret'}]");
        var saved=JArray.Parse(collection.ToJson());
        Assert.Equal(3,((JObject)saved[0]).Count);Assert.DoesNotContain("secret",collection.ToJson());
        Assert.Single(SavedVideoCollection.Parse(collection.ToJson()).Items);
    }
    [Fact] public void RemovesOnlySelectedVideo()
    {
        var collection=SavedVideoCollection.Parse(null);collection.Add("sm9","a",DateTimeOffset.UtcNow);collection.Add("sm10","b",DateTimeOffset.UtcNow);
        collection.Remove("sm9");Assert.Single(collection.Items);Assert.Equal("sm10",collection.Items[0].Id);
    }
    [Fact] public void RejectsCapacityOverflowWithoutDroppingExistingItems()
    {
        var collection=SavedVideoCollection.Parse(null);for(int i=1;i<=200;i++)collection.Add("sm"+i,"title",DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(()=>collection.Add("sm201","overflow",DateTimeOffset.UtcNow));
        Assert.Equal(200,collection.Items.Count);Assert.True(collection.Contains("sm1"));
        collection.Add("sm1","updated",DateTimeOffset.UtcNow);Assert.Equal(200,collection.Items.Count);
    }
    [Fact] public void FiltersInvalidAndDuplicateSavedIds()
    {
        var collection=SavedVideoCollection.Parse(@"[{'Id':'sm9','Title':'first'},{'Id':'sm9','Title':'duplicate'},{'Id':'https://example.invalid'},{'Id':'lv1'},null]");
        Assert.Single(collection.Items);Assert.Equal("first",collection.Items[0].Title);
        Assert.Throws<ArgumentException>(()=>collection.Add("sm9?cookie=secret","invalid",DateTimeOffset.UtcNow));
    }
    [Fact] public void CorruptJsonThrowsSoStoreDoesNotOverwriteIt()
    {Assert.Throws<Newtonsoft.Json.JsonReaderException>(()=>SavedVideoCollection.Parse("not json"));}
}
