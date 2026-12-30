using Microsoft.UI.Xaml.Media;

namespace DynamicWidget.Models;

public enum MediaStatus
{
    /// <summary>Ainda consultando o Windows (só no início do aplicativo).</summary>
    Loading,

    /// <summary>Nenhuma sessão do Spotify encontrada (aplicativo fechado ou indisponível).</summary>
    Disconnected,

    /// <summary>Spotify aberto, mas sem faixa carregada.</summary>
    NoTrack,

    /// <summary>Faixa disponível.</summary>
    Ready
}

/// <summary>Estado imutável da reprodução, publicado pelo <c>MediaService</c> na thread de UI.</summary>
public sealed record MediaSnapshot
{
    public MediaStatus Status { get; init; }
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public bool IsPlaying { get; init; }
    public TimeSpan Duration { get; init; }
    public TimeSpan Position { get; init; }
    public DateTimeOffset PositionTimestamp { get; init; } = DateTimeOffset.UtcNow;
    public bool CanSeek { get; init; }
    public bool CanPrevious { get; init; }
    public bool CanNext { get; init; }
    public bool CanPlayPause { get; init; }
    public ImageSource? Cover { get; init; }

    public static MediaSnapshot Loading { get; } = new() { Status = MediaStatus.Loading };
    public static MediaSnapshot Disconnected { get; } = new() { Status = MediaStatus.Disconnected };
    public static MediaSnapshot NoTrack { get; } = new() { Status = MediaStatus.NoTrack };

    /// <summary>Posição atual estimada (o Windows só informa a posição em eventos; o resto é extrapolado).</summary>
    public TimeSpan EstimatePosition()
    {
        if (!IsPlaying) return Position;

        var estimated = Position + (DateTimeOffset.UtcNow - PositionTimestamp);
        if (estimated < TimeSpan.Zero) return TimeSpan.Zero;
        return estimated > Duration ? Duration : estimated;
    }
}
