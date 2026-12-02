using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.ApplicationModel.Background;
using Windows.Data.Xml.Dom;
using Windows.Storage;
using Windows.UI.Notifications;
namespace NicoPlayerHohoema.Modern
{
    static class RankingTileService
    {
        public const string TaskName = "Hohoema.RankingTile";
        const uint UpdateIntervalMinutes = 12 * 60;
        static readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        public static string Term
        {
            get => RankingTileContent.NormalizeTerm(ApplicationData.Current.LocalSettings.Values["Ranking.LastTerm"] as string);
            set => ApplicationData.Current.LocalSettings.Values["Ranking.LastTerm"] = RankingTileContent.NormalizeTerm(value);
        }
        public static async Task InitializeAsync()
        {
            try
            {
                await BackgroundExecutionManager.RequestAccessAsync();
                var tasks = BackgroundTaskRegistration.AllTasks.Values.Where(task => task.Name == TaskName).ToList();
                var settings = ApplicationData.Current.LocalSettings.Values;
                var registeredInterval = settings["Ranking.TileIntervalMinutes"];
                if (tasks.Count != 1 || !(registeredInterval is int) || (int)registeredInterval != UpdateIntervalMinutes)
                {
                    foreach (var task in tasks) task.Unregister(false);
                    var builder = new BackgroundTaskBuilder { Name = TaskName };
                    builder.SetTrigger(new TimeTrigger(UpdateIntervalMinutes, false));
                    builder.AddCondition(new SystemCondition(SystemConditionType.InternetAvailable));
                    builder.Register();
                    settings["Ranking.TileIntervalMinutes"] = (int)UpdateIntervalMinutes;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Tile background registration unavailable: " + ex.GetType().Name); }
            await UpdateAsync(CancellationToken.None);
        }
        public static async Task UpdateAsync(CancellationToken cancellation)
        {
            try { await gate.WaitAsync(cancellation); }
            catch (OperationCanceledException) { return; }
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                using (var api = new NiconicoApiClient())
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(25)); var token = timeout.Token;
                    string term = Term;
                    var result = await new RankingService(api).GetAsync("all", term, 1, token);
                    var xmls = new List<string>();
                    foreach (var video in result.Items.Take(3))
                    {
                        string owner = video.Owner;
                        if (string.IsNullOrWhiteSpace(owner))
                        {
                            try { owner = (await new VideoService(api).GetAsync(video.Id, token)).Owner; }
                            catch (OperationCanceledException) { throw; }
                            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Tile owner unavailable: " + ex.GetType().Name); }
                        }
                        if (string.IsNullOrWhiteSpace(owner)) owner = "投稿者情報なし";
                        if (!string.IsNullOrEmpty(video.Thumbnail))
                            xmls.Add(RankingTileContent.Create(xmls.Count + 1, video.Title, owner, video.Thumbnail));
                    }
                    token.ThrowIfCancellationRequested();
                    if (Term != term || xmls.Count != 3) return; // Keep the previous complete set on failure.
                    var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                    updater.EnableNotificationQueue(true); updater.Clear();
                    for (int i = 0; i < xmls.Count; i++)
                    {
                        var xml = new XmlDocument(); xml.LoadXml(xmls[i]);
                        updater.Update(new TileNotification(xml) { Tag = "rank" + (i + 1), ExpirationTime = DateTimeOffset.UtcNow.AddDays(1) });
                    }
                    System.Diagnostics.Debug.WriteLine("Ranking tile updated: top=3 term=" + term);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Ranking tile update failed: " + ex.GetType().Name); }
            finally { gate.Release(); }
        }
    }
}
