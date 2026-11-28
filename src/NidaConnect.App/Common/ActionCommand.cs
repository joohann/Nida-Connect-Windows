using System.Windows.Input;

namespace NidaConnect.App.Common;

/// <summary>An always-enabled command that runs one action.</summary>
internal sealed class ActionCommand(Action action) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => action();
}
