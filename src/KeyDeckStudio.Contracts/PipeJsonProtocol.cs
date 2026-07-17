using System.Text.Json;
using System.Text.Json.Serialization;

namespace KeyDeckStudio.Contracts;

/// <summary>
/// Serializes local named-pipe messages using strict, size-bounded UTF-8 JSON.
/// </summary>
public static class PipeJsonProtocol
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = false,
        MaxDepth = 16,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = false,
    };

    /// <summary>Serializes and validates one request.</summary>
    /// <param name="request">Request to serialize.</param>
    /// <returns>Bounded UTF-8 JSON.</returns>
    /// <exception cref="InvalidDataException">The request or serialized payload violates protocol boundaries.</exception>
    public static byte[] SerializeRequest(AgentRequest request)
    {
        PipeContractValidator.ValidateRequest(request);
        return SerializeBounded(request);
    }

    /// <summary>Deserializes and validates one request.</summary>
    /// <param name="utf8Json">Bounded UTF-8 JSON.</param>
    /// <returns>A validated request.</returns>
    /// <exception cref="InvalidDataException">The payload is empty, oversized, null, or semantically invalid.</exception>
    /// <exception cref="JsonException">The payload is not valid contract JSON.</exception>
    public static AgentRequest DeserializeRequest(ReadOnlySpan<byte> utf8Json)
    {
        var request = DeserializeBounded<AgentRequest>(utf8Json);
        PipeContractValidator.ValidateRequest(request);
        return request;
    }

    /// <summary>Serializes and validates one response.</summary>
    /// <param name="response">Response to serialize.</param>
    /// <returns>Bounded UTF-8 JSON.</returns>
    /// <exception cref="InvalidDataException">The response or serialized payload violates protocol boundaries.</exception>
    public static byte[] SerializeResponse(AgentResponse response)
    {
        PipeContractValidator.ValidateResponse(response);
        return SerializeBounded(response);
    }

    /// <summary>Deserializes and validates one response.</summary>
    /// <param name="utf8Json">Bounded UTF-8 JSON.</param>
    /// <returns>A validated response.</returns>
    /// <exception cref="InvalidDataException">The payload is empty, oversized, null, or semantically invalid.</exception>
    /// <exception cref="JsonException">The payload is not valid contract JSON.</exception>
    public static AgentResponse DeserializeResponse(ReadOnlySpan<byte> utf8Json)
    {
        var response = DeserializeBounded<AgentResponse>(utf8Json);
        PipeContractValidator.ValidateResponse(response);
        return response;
    }

    private static byte[] SerializeBounded<T>(T value)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);
        if (payload.Length > PipeProtocolConstants.MaximumMessageBytes)
        {
            throw new InvalidDataException("The IPC message exceeds the maximum encoded size.");
        }

        return payload;
    }

    private static T DeserializeBounded<T>(ReadOnlySpan<byte> utf8Json)
    {
        if (utf8Json.IsEmpty || utf8Json.Length > PipeProtocolConstants.MaximumMessageBytes)
        {
            throw new InvalidDataException("The IPC message is empty or exceeds the maximum encoded size.");
        }

        return JsonSerializer.Deserialize<T>(utf8Json, SerializerOptions)
            ?? throw new InvalidDataException("The IPC message cannot be null.");
    }
}
