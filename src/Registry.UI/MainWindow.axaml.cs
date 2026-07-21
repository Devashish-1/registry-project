using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;

namespace Registry.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private void OnDrop(object? sender, Avalonia.Input.DragEventArgs e)
    {
        var item = e.DataTransfer.Items.FirstOrDefault(i => i.Formats.Contains(Avalonia.Input.DataFormat.File));
        if (item != null && item.TryGetRaw(Avalonia.Input.DataFormat.File) is System.Collections.IEnumerable enumerable)
        {
            var storageItems = enumerable.Cast<Avalonia.Platform.Storage.IStorageItem>().ToList();
            var first = storageItems.FirstOrDefault();
            if (first != null && DataContext is MainViewModel vm)
            {
                vm.ImportFilePath = first.Path.LocalPath;
            }
        }
    }
}