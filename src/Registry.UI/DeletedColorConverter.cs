using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Registry.UI;

public class DeletedColorConverter : IValueConverter
{
    public static readonly DeletedColorConverter FolderIconColor = new DeletedColorConverter(true);
    public static readonly DeletedColorConverter TextColor = new DeletedColorConverter(false);

    private readonly bool _isIcon;

    public DeletedColorConverter()
    {
        _isIcon = false;
    }

    public DeletedColorConverter(bool isIcon)
    {
        _isIcon = isIcon;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool isDeleted = value is bool b && b;
        if (_isIcon)
        {
            // Return red folder icon color if deleted, yellow/amber if active
            return isDeleted ? SolidColorBrush.Parse("#EF4444") : SolidColorBrush.Parse("#F59E0B");
        }
        else
        {
            // Return reddish text if deleted, normal light gray if active
            return isDeleted ? SolidColorBrush.Parse("#F87171") : SolidColorBrush.Parse("#E2E8F0");
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
