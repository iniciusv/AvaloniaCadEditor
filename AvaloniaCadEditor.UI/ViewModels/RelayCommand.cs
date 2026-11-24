using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AvaloniaCadEditor.UI.ViewModels;

public class RelayCommand : ICommand
{
    private readonly Action? _execute;
    private readonly Func<Task>? _executeAsync;
    private readonly Action<Exception>? _onError;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    /// <summary>
    /// Comando de trabalho assíncrono. <see cref="ICommand.Execute"/> é <c>void</c>, então ninguém espera a
    /// Task: uma exceção que escapasse dela derrubaria o app (era o que acontecia passando um lambda
    /// <c>async</c> ao construtor de <see cref="Action"/>). Por isso o tratador é obrigatório, em geral a
    /// barra de status. Cancelamento não é erro e não chega a ele.
    /// </summary>
    public RelayCommand(Func<Task> execute, Action<Exception> onError, Func<bool>? canExecute = null)
    {
        _executeAsync = execute ?? throw new ArgumentNullException(nameof(execute));
        _onError = onError ?? throw new ArgumentNullException(nameof(onError));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute == null || _canExecute();

    // Roda de forma síncrona até o primeiro await, como antes. A Task de ExecuteAsync nunca falha (os erros
    // vão ao tratador), então pode ser descartada.
    public void Execute(object? parameter)
    {
        if (_executeAsync != null) _ = ExecuteAsync();
        else _execute!();
    }

    /// <summary>Executa e deixa esperar o fim. Erros vão ao tratador, como no clique.</summary>
    public async Task ExecuteAsync()
    {
        if (_executeAsync == null)
        {
            _execute!();
            return;
        }

        try
        {
            await _executeAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _onError!(ex);
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Predicate<T?>? _canExecute;

    public RelayCommand(Action<T?> execute, Predicate<T?>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute == null || _canExecute((T?)parameter);

    public void Execute(object? parameter) => _execute((T?)parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
