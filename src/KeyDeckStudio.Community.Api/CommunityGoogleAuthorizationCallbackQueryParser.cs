using KeyDeckStudio.Identity;

namespace KeyDeckStudio.Community.Api;

/// <summary>
/// Pure strict parser from decoded Google query pairs to the reviewed callback.
/// The opaque attempt ID is supplied separately and cannot be selected by query.
/// </summary>
internal static class CommunityGoogleAuthorizationCallbackQueryParser
{
    internal const int MaximumDecodedCharacters = 2112;

    internal static bool TryParse(
        Guid authorizationAttemptId,
        IReadOnlyList<KeyValuePair<string, string?>> parameters,
        out CommunityGoogleAuthorizationCallback? callback)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        callback = null;
        if (authorizationAttemptId == Guid.Empty || parameters.Count != 2)
        {
            return false;
        }

        var fields = QueryFields.None;
        var decodedCharacters = 0L;
        string? state = null;
        string? code = null;
        CommunityGoogleAuthorizationError? error = null;
        foreach (var parameter in parameters)
        {
            if (parameter.Key is null ||
                parameter.Value is null ||
                parameter.Key.Length is < 1 or > 16 ||
                parameter.Value.Length is < 1 or > 2048)
            {
                return false;
            }

            decodedCharacters += parameter.Key.Length + parameter.Value.Length;
            if (decodedCharacters > MaximumDecodedCharacters)
            {
                return false;
            }

            if (string.Equals(parameter.Key, "state", StringComparison.Ordinal))
            {
                if ((fields & QueryFields.State) != 0)
                {
                    return false;
                }

                fields |= QueryFields.State;
                state = parameter.Value;
            }
            else if (string.Equals(parameter.Key, "code", StringComparison.Ordinal))
            {
                if ((fields & QueryFields.Code) != 0)
                {
                    return false;
                }

                fields |= QueryFields.Code;
                code = parameter.Value;
            }
            else if (string.Equals(parameter.Key, "error", StringComparison.Ordinal))
            {
                if ((fields & QueryFields.Error) != 0 ||
                    !TryMapError(parameter.Value, out var mapped))
                {
                    return false;
                }

                fields |= QueryFields.Error;
                error = mapped;
            }
            else
            {
                return false;
            }
        }

        if (fields is not (QueryFields.State | QueryFields.Code) and
            not (QueryFields.State | QueryFields.Error))
        {
            return false;
        }

        var candidate = new CommunityGoogleAuthorizationCallback(
            IdentityContractValidator.CurrentVersion,
            authorizationAttemptId,
            state!,
            code,
            error);
        try
        {
            CommunityGoogleAuthorizationCallbackPolicy.Validate(candidate);
            callback = candidate;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryMapError(
        string value,
        out CommunityGoogleAuthorizationError error)
    {
        switch (value)
        {
            case "access_denied":
                error = CommunityGoogleAuthorizationError.AccessDenied;
                return true;
            case "server_error":
                error = CommunityGoogleAuthorizationError.ServerError;
                return true;
            case "temporarily_unavailable":
                error = CommunityGoogleAuthorizationError.TemporarilyUnavailable;
                return true;
            default:
                error = default;
                return false;
        }
    }

    [Flags]
    private enum QueryFields
    {
        None = 0,
        State = 1,
        Code = 2,
        Error = 4,
    }
}
