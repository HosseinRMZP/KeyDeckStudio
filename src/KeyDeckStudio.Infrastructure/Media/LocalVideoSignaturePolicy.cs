namespace KeyDeckStudio.Infrastructure.Media;

internal static class LocalVideoSignaturePolicy
{
    private static ReadOnlySpan<byte> EbmlHeader => [0x1A, 0x45, 0xDF, 0xA3];

    internal static bool Matches(ReadOnlySpan<byte> header, string extension) =>
        extension switch
        {
            ".mp4" => header.Length >= 12 && header.Slice(4, 4).SequenceEqual("ftyp"u8),
            ".webm" => IsWebM(header),
            _ => false,
        };

    private static bool IsWebM(ReadOnlySpan<byte> header)
    {
        if (header.Length < EbmlHeader.Length || !header[..EbmlHeader.Length].SequenceEqual(EbmlHeader))
        {
            return false;
        }

        return header.IndexOf("webm"u8) >= 0;
    }
}
