using System.ComponentModel;
using System.Runtime.CompilerServices;
using MssqlTools.SsmsTextSearch.Domain.Models;

namespace MssqlTools.SsmsTextSearch.UI.ViewModels;

public sealed class ScriptDatabaseObjectItemViewModel : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _includeData;

    public ScriptDatabaseObjectItemViewModel(DatabaseObjectDescriptor source)
    {
        Source = source;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public DatabaseObjectDescriptor Source { get; }

    public string SchemaName => Source.SchemaName;

    public string? ParentSchemaName => Source.ParentSchemaName;

    public string? ParentObjectName => Source.ParentObjectName;

    public string ObjectName => Source.ObjectName;

    public string ObjectTypeCode => Source.ObjectTypeCode;

    public string ObjectTypeDisplayName => Source.ObjectTypeDisplayName;

    public string Location => Source.Location;

    public bool SupportsDataScript => Source.SupportsDataScript;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            if (!_isSelected)
            {
                IncludeData = false;
            }

            OnPropertyChanged();
        }
    }

    public bool IncludeData
    {
        get => _includeData;
        set
        {
            bool normalized = SupportsDataScript && IsSelected && value;
            if (_includeData == normalized)
            {
                return;
            }

            _includeData = normalized;
            OnPropertyChanged();
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
