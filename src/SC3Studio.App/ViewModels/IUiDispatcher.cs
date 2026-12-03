using System.Windows.Threading;

namespace SC3Studio.App.ViewModels;

public interface IUiDispatcher
{
    void Post(Action action);
}

internal sealed class WpfUiDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public void Post(Action action) => dispatcher.InvokeAsync(action, DispatcherPriority.Background);
}
