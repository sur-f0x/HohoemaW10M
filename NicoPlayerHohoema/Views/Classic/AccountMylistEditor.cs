using System;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Dialogs
{
    public sealed class ClassicMylistIconChoice
    {
        public Windows.UI.Color Color => Windows.UI.Colors.Gray;
        public string IconType => "既定";
    }
    public sealed class ClassicMylistEditState
    {
        readonly AccountMylist original;
        public string DialogTitle => original == null ? "マイリストを作成" : "マイリスト情報を編集";
        public ClassicNotifyValue<string> MylistName { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<string> MylistDescription { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<int> MylistIsPublicIndex { get; } = new ClassicNotifyValue<int>();
        public ClassicNotifyValue<int> MylistDefaultSortIndex { get; } = new ClassicNotifyValue<int>();
        public ClassicNotifyValue<bool> CanEditCompletion { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<string> LastErrorMessage { get; } = new ClassicNotifyValue<string>();
        public ClassicMylistIconChoice[] IconTypeList { get; } = { new ClassicMylistIconChoice() };
        public ClassicNotifyValue<ClassicMylistIconChoice> MylistIconType { get; } = new ClassicNotifyValue<ClassicMylistIconChoice>();
        public string[] MylistDefaultSortList { get; } = {
            "追加が新しい順", "追加が古い順", "投稿が新しい順", "投稿が古い順", "タイトル（逆順）", "タイトル順",
            "再生数が多い順", "再生数が少ない順", "コメント更新が新しい順", "コメント更新が古い順", "コメント数が多い順", "コメント数が少ない順",
            "マイリスト数が多い順", "マイリスト数が少ない順", "再生時間が長い順", "再生時間が短い順", "メモ（逆順）", "メモ順" };
        public ClassicMylistEditState(AccountMylist original)
        {
            this.original = original;
            MylistName.Value = original?.Label ?? ""; MylistDescription.Value = original?.Description ?? "";
            MylistIsPublicIndex.Value = original?.IsPublic == true ? 0 : 1;
            MylistDefaultSortIndex.Value = Math.Max(0, Array.IndexOf(AccountMylistService.SortKeys, original?.SortKey ?? "addedAt")) * 2 + (original?.SortOrder == "asc" ? 1 : 0);
            int sortIndex = MylistDefaultSortIndex.Value, visibility = MylistIsPublicIndex.Value;
            MylistDefaultSortIndex.PropertyChanged += (s, e) => {
                if (MylistDefaultSortIndex.Value < 0 || MylistDefaultSortIndex.Value >= MylistDefaultSortList.Length) MylistDefaultSortIndex.Value = sortIndex;
                else sortIndex = MylistDefaultSortIndex.Value;
            };
            MylistIsPublicIndex.PropertyChanged += (s, e) => {
                if (MylistIsPublicIndex.Value < 0 || MylistIsPublicIndex.Value > 1) MylistIsPublicIndex.Value = visibility;
                else visibility = MylistIsPublicIndex.Value;
            };
            MylistIconType.Value = IconTypeList[0];
            MylistName.PropertyChanged += (s, e) => Validate(); Validate();
        }
        void Validate()
        {
            CanEditCompletion.Value = !string.IsNullOrWhiteSpace(MylistName.Value) && MylistName.Value.Length <= 100;
            LastErrorMessage.Value = CanEditCompletion.Value ? "" : "名前は1～100文字で入力してください。";
        }
        public AccountMylist Value => new AccountMylist { Id = original?.Id ?? 0, Label = MylistName.Value, Description = MylistDescription.Value,
            IsPublic = MylistIsPublicIndex.Value == 0, SortKey = AccountMylistService.SortKeys[Math.Max(0, Math.Min(17, MylistDefaultSortIndex.Value)) / 2],
            SortOrder = MylistDefaultSortIndex.Value % 2 == 0 ? "desc" : "asc" };
    }
    public sealed partial class EditMylistGroupDialog : ContentDialog
    {
        public ClassicMylistEditState Model { get; }
        public EditMylistGroupDialog() : this(null) { }
        public EditMylistGroupDialog(AccountMylist list)
        {
            InitializeComponent(); Width = double.NaN; MaxWidth = 400;
            Model = new ClassicMylistEditState(list); DataContext = Model;
        }
    }
}
