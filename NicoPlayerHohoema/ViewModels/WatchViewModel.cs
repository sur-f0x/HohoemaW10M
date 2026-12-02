using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
namespace NicoPlayerHohoema.Modern
{
    public sealed class WatchViewModel:INotifyPropertyChanged
    {
        string title="動画を選択してください。",owner="",counts="",description="",tags="",relatedStatus="";int version;
        public string Title {get=>title;private set{title=value;Changed(nameof(Title));}}
        public string Owner {get=>owner;private set{owner=value;Changed(nameof(Owner));}}
        public string Counts {get=>counts;private set{counts=value;Changed(nameof(Counts));}}
        public string Description {get=>description;private set{description=value;Changed(nameof(Description));}}
        public string Tags {get=>tags;private set{tags=value;Changed(nameof(Tags));}}
        public string RelatedStatus {get=>relatedStatus;private set{relatedStatus=value;Changed(nameof(RelatedStatus));}}
        public ObservableCollection<string> TagItems {get;}=new ObservableCollection<string>();
        public ObservableCollection<VideoSummary> Related {get;}=new ObservableCollection<VideoSummary>();
        public VideoDetails Details {get;private set;}
        public VideoRelatedContents Navigation { get; private set; }
        public VideoSummary JumpVideo { get; private set; }
        public bool RelatedLoading { get; private set; }
        public VideoSummary NextPart => Navigation?.NextPart;
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
        public void Reset(){version++;Details=null;Navigation=null;JumpVideo=null;RelatedLoading=false;Changed(nameof(Details));Changed(nameof(NextPart));Changed(nameof(JumpVideo));Changed(nameof(RelatedLoading));Title="動画を読み込んでいます...";Owner="";Counts="";Description="";Tags="";TagItems.Clear();RelatedStatus="";Related.Clear();}
        public void LoadOffline(OfflineVideo entry)
        {
            Reset(); Details = entry.Details; Changed(nameof(Details));
            Title = entry.Video.Title; Owner = "投稿者: " + (Details?.Owner ?? "");
            Counts = entry.Video.Counts; Description = Details?.Description ?? "";
            Tags = Details?.Tags ?? "";
            if (Details?.TagNames != null) foreach (var tag in Details.TagNames) TagItems.Add(tag);
            RelatedStatus = "オフラインキャッシュを再生しています。";
            if (entry.Related != null) foreach (var related in entry.Related) Related.Add(related);
            Navigation = entry.Navigation; JumpVideo = Navigation?.JumpVideo;
            Changed(nameof(NextPart)); Changed(nameof(JumpVideo));
        }
        public async Task LoadAsync(NiconicoApiClient api,VideoInfo video,CancellationToken token)
        {
            int current=version;Title=video.Title;Counts=video.Id+" ・ 再生 "+video.Views.ToString("N0");RelatedStatus="関連動画を読み込んでいます...";
            var service=new VideoDetailsService(api);
            await Task.WhenAll(LoadDetails(service,video,current,token),LoadRelated(api,service,video,current,token));
        }
        async Task LoadDetails(VideoDetailsService service,VideoInfo video,int current,CancellationToken token)
        {
            try
            {
                var d=await service.GetAsync(video,token);if(token.IsCancellationRequested||current!=version)return;
                Details=d;Changed(nameof(Details));
                Title=d.Title;Owner="投稿者: "+d.Owner;
                DateTimeOffset date;string posted=DateTimeOffset.TryParse(d.RegisteredAt,out date)?date.ToLocalTime().ToString("yyyy/MM/dd"):"";
                var duration=TimeSpan.FromSeconds(d.DurationSeconds);
                Counts=d.Id+" ・ 再生 "+d.Views.ToString("N0")+" ・ コメント "+d.Comments.ToString("N0")+"\n"+posted+" ・ "+((int)duration.TotalMinutes)+":"+duration.Seconds.ToString("00");
                Description=d.Description;Tags=d.Tags;TagItems.Clear();foreach(var tag in d.TagNames)TagItems.Add(tag);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(current==version&&!token.IsCancellationRequested)Owner="投稿者・詳細を取得できませんでした。";System.Diagnostics.Debug.WriteLine("Video details failed (playback continues): "+ex.GetType().Name);}
        }
        public async Task LoadJumpAsync(NiconicoApiClient api, VideoInfo video, System.Collections.Generic.IReadOnlyList<VideoComment> comments, CancellationToken token)
        {
            int current = version;
            string id = VideoRelatedService.JumpId(comments, video.Id); if (id == null) return;
            try
            {
                var card = await new VideoRelatedService(api).GetSummaryAsync(id, token);
                if (token.IsCancellationRequested || current != version) return;
                JumpVideo = card ?? new VideoSummary { Id = id, Title = id }; Changed(nameof(JumpVideo));
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Jump video unavailable: " + ex.GetType().Name); }
        }
        async Task LoadRelated(NiconicoApiClient api, VideoDetailsService service,VideoInfo video,int current,CancellationToken token)
        {
            RelatedLoading=true;Changed(nameof(RelatedLoading));
            try
            {
                Func<Task<System.Collections.Generic.IReadOnlyList<VideoSummary>>> getRecommendations = async () => {
                    try { return await service.GetRelatedAsync(video, token); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Recommendations unavailable: " + ex.GetType().Name); return null; }
                };
                Func<Task<VideoRelatedContents>> getNavigation = async () => {
                    try { return await new VideoRelatedService(api).GetAsync(video, token); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Next part unavailable: " + ex.GetType().Name); return null; }
                };
                var recommendation = getRecommendations(); var navigation = getNavigation();
                await Task.WhenAll(recommendation, navigation);
                if(token.IsCancellationRequested||current!=version)return;
                Navigation = navigation.Result; Changed(nameof(NextPart));
                var videos = recommendation.Result ?? Navigation?.DescriptionVideos ?? new System.Collections.Generic.List<VideoSummary>();
                Related.Clear();foreach(var summary in videos)Related.Add(summary);RelatedStatus=videos.Count==0?"関連動画はありません。":"";
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(current==version&&!token.IsCancellationRequested)RelatedStatus="関連動画を取得できませんでした。";System.Diagnostics.Debug.WriteLine("Related videos failed (playback continues): "+ex.GetType().Name);}
            finally { if(current==version) {RelatedLoading=false;Changed(nameof(RelatedLoading));} }
        }
    }
}


