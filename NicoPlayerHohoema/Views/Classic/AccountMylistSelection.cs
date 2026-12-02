using System;
using System.Collections.Generic;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Views;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Dialogs
{
    public sealed class ClassicMylistSelectionContainer
    {
        readonly Action changed;
        AccountMylist selected;
        public string Label => "マイリスト";
        public IEnumerable<AccountMylist> Items { get; }
        public AccountMylist SelectedItem { get => selected; set { selected = value; changed(); } }
        public ClassicMylistSelectionContainer(IEnumerable<AccountMylist> items, Action changed) { Items = items; this.changed = changed; }
    }
    public sealed class ClassicMylistSelectionState
    {
        public string Title => "マイリストに追加";
        public ClassicNotifyValue<bool> IsValidItemSelected { get; } = new ClassicNotifyValue<bool>();
        public ClassicMylistSelectionContainer[] SelectableContainerList { get; }
        public ClassicNotifyValue<ClassicMylistSelectionContainer> SelectedContainer { get; } = new ClassicNotifyValue<ClassicMylistSelectionContainer>();
        public AccountMylist SelectedItem => SelectedContainer.Value?.SelectedItem;
        public ClassicMylistSelectionState(IEnumerable<AccountMylist> items)
        {
            SelectableContainerList = new[] { new ClassicMylistSelectionContainer(items, () => IsValidItemSelected.Value = SelectedItem != null) };
            SelectedContainer.Value = SelectableContainerList[0];
        }
    }
    public sealed partial class ContentSelectDialog : ContentDialog
    {
        public ClassicMylistSelectionState Model { get; }
        public ContentSelectDialog() : this(new AccountMylist[0]) { }
        public ContentSelectDialog(IEnumerable<AccountMylist> lists) { InitializeComponent(); Model = new ClassicMylistSelectionState(lists); DataContext = Model; }
    }
}
