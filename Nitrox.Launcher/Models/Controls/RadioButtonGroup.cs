using System;
using Avalonia;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace Nitrox.Launcher.Models.Controls;

public partial class RadioButtonGroup : ItemsControl
{
    /// <summary>
    ///     Enum type whose values are used as items of this group.
    /// </summary>
    [GeneratedDirectProperty]
    public partial Type? Enum { get; set; }

    [GeneratedDirectProperty]
    public partial RelayCommand<Button> ItemClickCommand { get; private set; }

    [GeneratedStyledProperty]
    public partial object? SelectedItem { get; set; }

    public RadioButtonGroup()
    {
        ItemClickCommand = new RelayCommand<Button>(param => SelectedItem = param.Tag);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EnumProperty && change.GetNewValue<Type?>() is { IsEnum: true } enumType)
        {
            ItemsSource = System.Enum.GetValues(enumType);
        }
    }

    protected override Type StyleKeyOverride { get; } = typeof(ItemsControl);
}
