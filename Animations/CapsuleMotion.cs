using System.Numerics;
using Microsoft.UI.Composition;
using Windows.UI.ViewManagement;

namespace DynamicWidget.Animations;

/// <summary>
/// Parâmetros e fábricas das animações da cápsula. Todas rodam na thread do compositor (GPU):
/// a UI thread só dispara o início e fica livre durante a transição.
/// Respeita "Efeitos de animação" do Windows: com animações desligadas, forma e posição mudam na hora
/// e só ficam fades curtos (troca de conteúdo sem movimento).
/// </summary>
public static class CapsuleMotion
{
    /// <summary>Ajuste fino da mola: período maior = movimento mais lento; razão perto de 1 = quase sem "balanço".</summary>
    public static readonly TimeSpan SpringPeriod = TimeSpan.FromMilliseconds(52);

    /// <summary>Definido pelas configurações (Suave / Equilibrada / Elástica).</summary>
    public static float SpringDampingRatio { get; private set; } = 0.86f;

    public static void SetStyle(Models.MotionStyle style) => SpringDampingRatio = style switch
    {
        Models.MotionStyle.Smooth => 0.98f,
        Models.MotionStyle.Bouncy => 0.68f,
        _ => 0.86f
    };

    private static readonly UISettings SystemSettings = new();

    /// <summary>Lido a cada transição: acompanha a configuração do Windows sem reiniciar o app.</summary>
    public static bool AnimationsEnabled
    {
        get
        {
            try { return SystemSettings.AnimationsEnabled; }
            catch { return true; }
        }
    }

    /// <summary>Tamanho, posição e raio da cápsula.</summary>
    public static CompositionAnimation Shape(Compositor compositor, Vector2 finalValue)
    {
        if (!AnimationsEnabled)
        {
            var instant = compositor.CreateVector2KeyFrameAnimation();
            instant.InsertKeyFrame(1f, finalValue);
            instant.Duration = TimeSpan.FromMilliseconds(1);
            return instant;
        }

        var animation = compositor.CreateSpringVector2Animation();
        animation.FinalValue = finalValue;
        animation.DampingRatio = SpringDampingRatio;
        animation.Period = SpringPeriod;
        return animation;
    }

    /// <summary>Propriedade <c>Translation</c> dos elementos XAML (posição do conteúdo junto com a cápsula).</summary>
    public static CompositionAnimation Translation(Compositor compositor, Vector3 finalValue)
    {
        if (!AnimationsEnabled)
        {
            var instant = compositor.CreateVector3KeyFrameAnimation();
            instant.InsertKeyFrame(1f, finalValue);
            instant.Duration = TimeSpan.FromMilliseconds(1);
            instant.Target = "Translation";
            return instant;
        }

        var animation = compositor.CreateSpringVector3Animation();
        animation.FinalValue = finalValue;
        animation.DampingRatio = SpringDampingRatio;
        animation.Period = SpringPeriod;
        animation.Target = "Translation";
        return animation;
    }

    public static ScalarKeyFrameAnimation Fade(Compositor compositor, float to, TimeSpan duration, TimeSpan delay)
    {
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1f, to, Decelerate(compositor));
        animation.Duration = duration;
        animation.DelayTime = delay;
        return animation;
    }

    /// <summary>Leve escala de entrada/saída das seções (propriedade <c>Scale</c> do visual do compositor).</summary>
    public static CompositionAnimation Scale(Compositor compositor, float? from, float to, TimeSpan duration, TimeSpan delay)
    {
        var animation = compositor.CreateVector3KeyFrameAnimation();
        if (from is { } start)
        {
            animation.InsertKeyFrame(0f, new Vector3(start, start, 1f));
            animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay; // já começa reduzido
        }
        animation.InsertKeyFrame(1f, new Vector3(to, to, 1f), Decelerate(compositor));
        animation.Duration = AnimationsEnabled ? duration : TimeSpan.FromMilliseconds(1);
        animation.DelayTime = AnimationsEnabled ? delay : TimeSpan.Zero;
        return animation;
    }

    /// <summary>Desaceleração suave (rápida no início, assenta devagar), sem overshoot.</summary>
    private static CubicBezierEasingFunction Decelerate(Compositor compositor)
        => compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0f), new Vector2(0f, 1f));
}
