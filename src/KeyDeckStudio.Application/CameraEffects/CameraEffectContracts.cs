namespace KeyDeckStudio.Application.CameraEffects;

/// <summary>Describes one typed effect without creating or activating a session.</summary>
/// <param name="ContractVersion">The positive descriptor version.</param>
/// <param name="ProviderId">The stable provider ID.</param>
/// <param name="EffectId">The provider-scoped effect ID.</param>
/// <param name="DisplayName">The safe user-facing effect name.</param>
public sealed record CameraEffectDescriptor(
    int ContractVersion,
    string ProviderId,
    string EffectId,
    string DisplayName);

/// <summary>Identifies an approved camera input without exposing frame data.</summary>
public interface ICameraInputSource
{
    /// <summary>Gets the provider-scoped source ID.</summary>
    string SourceId { get; }
}

/// <summary>Identifies an approved output destination.</summary>
public interface ICameraOutputSink
{
    /// <summary>Gets the provider-scoped sink ID.</summary>
    string SinkId { get; }
}

/// <summary>Owns the bounded lifetime of one camera-effect pipeline.</summary>
public interface ICameraEffectSession : IAsyncDisposable
{
    /// <summary>Activates one allowlisted effect.</summary>
    /// <param name="effectId">The provider-scoped effect ID.</param>
    /// <param name="cancellationToken">Cancels the bounded operation.</param>
    ValueTask SetEffectAsync(string effectId, CancellationToken cancellationToken);

    /// <summary>Clears the active effect and restores the provider's safe state.</summary>
    /// <param name="cancellationToken">Cancels the bounded operation.</param>
    ValueTask ClearEffectAsync(CancellationToken cancellationToken);
}

/// <summary>Creates typed, cancellable camera-effect sessions.</summary>
public interface ICameraEffectProvider
{
    /// <summary>Gets the stable provider ID.</summary>
    string ProviderId { get; }

    /// <summary>Returns bounded inert effect descriptors.</summary>
    /// <param name="cancellationToken">Cancels enumeration.</param>
    /// <returns>The available effect descriptors.</returns>
    ValueTask<IReadOnlyList<CameraEffectDescriptor>> GetEffectsAsync(
        CancellationToken cancellationToken);

    /// <summary>Creates a session between one approved input and output.</summary>
    /// <param name="input">The approved input source.</param>
    /// <param name="output">The approved output sink.</param>
    /// <param name="cancellationToken">Cancels session creation.</param>
    /// <returns>The owned session.</returns>
    ValueTask<ICameraEffectSession> CreateSessionAsync(
        ICameraInputSource input,
        ICameraOutputSink output,
        CancellationToken cancellationToken);
}
