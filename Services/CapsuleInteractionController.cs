using Microsoft.UI.Xaml;

namespace DynamicWidget.Services;

/// <summary>
/// Regras de intenção do mouse (spec, seção 4):
/// hover 500 ms → expande; saiu antes → cancela; saiu da área → 300 ms → recolhe;
/// voltou nesse intervalo → cancela o recolhimento; clique → expande na hora.
///
/// Os eventos PointerEntered/Exited do XAML são só "dicas": quando a janela muda de região ou o conteúdo
/// se move sob um cursor parado, o XAML pode disparar um Exited sem um Entered correspondente. Por isso,
/// quando um timer vence, a decisão final é tomada pela posição REAL do cursor (<paramref name="isCursorInside"/>).
/// Isso elimina o ciclo expande/recolhe. Os timers são de disparo único e só existem com uma intenção pendente.
/// </summary>
public sealed class CapsuleInteractionController
{
    public static readonly TimeSpan ExpandDelay = TimeSpan.FromMilliseconds(500);
    public static readonly TimeSpan CollapseDelay = TimeSpan.FromMilliseconds(300);

    private readonly DispatcherTimer _expandTimer = new() { Interval = ExpandDelay };
    private readonly DispatcherTimer _collapseTimer = new() { Interval = CollapseDelay };
    private readonly Action _expand;
    private readonly Action _collapse;
    private readonly Func<bool> _isCursorInside;

    /// <summary>Verdadeiro enquanto a cápsula está expandida OU expandindo.</summary>
    public bool IsExpanded { get; private set; }

    public CapsuleInteractionController(Action expand, Action collapse, Func<bool> isCursorInside)
    {
        _expand = expand;
        _collapse = collapse;
        _isCursorInside = isCursorInside;

        _expandTimer.Tick += (_, _) =>
        {
            _expandTimer.Stop();
            if (!IsExpanded && _isCursorInside())
            {
                Expand();
            }
        };

        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (IsExpanded && !_isCursorInside())
            {
                Collapse();
            }
        };
    }

    /// <summary>Atrasos de abrir/fechar definidos nas configurações.</summary>
    public void SetDelays(TimeSpan expand, TimeSpan collapse)
    {
        _expandTimer.Interval = expand > TimeSpan.Zero ? expand : TimeSpan.FromMilliseconds(1);
        _collapseTimer.Interval = collapse > TimeSpan.Zero ? collapse : TimeSpan.FromMilliseconds(1);
    }

    public void OnPointerEntered()
    {
        _collapseTimer.Stop();
        if (!IsExpanded && !_expandTimer.IsEnabled)
        {
            _expandTimer.Start();
        }
    }

    public void OnPointerExited()
    {
        _expandTimer.Stop();
        // Não reinicia um recolhimento já pendente: o movimento do mouse fora da cápsula chama isto várias vezes.
        if (IsExpanded && !_collapseTimer.IsEnabled)
        {
            _collapseTimer.Start();
        }
    }

    public void OnClick()
    {
        _expandTimer.Stop();
        _collapseTimer.Stop();
        if (!IsExpanded)
        {
            Expand();
        }
    }

    public void Stop()
    {
        _expandTimer.Stop();
        _collapseTimer.Stop();
    }

    private void Expand()
    {
        IsExpanded = true;
        _expand();
    }

    private void Collapse()
    {
        IsExpanded = false;
        _collapse();
    }
}
