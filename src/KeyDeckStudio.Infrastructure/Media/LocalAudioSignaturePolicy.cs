namespace KeyDeckStudio.Infrastructure.Media;

internal static class LocalAudioSignaturePolicy
{
    private static readonly byte[] AsfHeader =
        [0x30, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11, 0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C];

    internal static bool Matches(ReadOnlySpan<byte> header, string extension) =>
        extension switch
        {
            ".wav" => header.Length >= 12 &&
                      header[..4].SequenceEqual("RIFF"u8) &&
                      header.Slice(8, 4).SequenceEqual("WAVE"u8),
            ".mp3" => header.Length >= 3 &&
                      (header[..3].SequenceEqual("ID3"u8) ||
                       (header[0] == 0xFF && (header[1] & 0xE0) == 0xE0)),
            ".wma" => header.Length >= AsfHeader.Length && header[..AsfHeader.Length].SequenceEqual(AsfHeader),
            _ => false,
        };
}
