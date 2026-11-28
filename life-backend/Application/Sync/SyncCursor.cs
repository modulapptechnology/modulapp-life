using System.Buffers.Binary;

namespace Life.Application.Sync;

public static class SyncCursor
{
    private const int _length = sizeof(long);

    public static bool TryParse(string? cursor, out long version)
    {
        version = 0;

        if (string.IsNullOrWhiteSpace(cursor))
        {
            return true;
        }

        var buffer = new byte[_length];

        if (!Convert.TryFromBase64String(cursor, buffer, out var written) || written != _length)
        {
            return false;
        }

        version = BinaryPrimitives.ReadInt64BigEndian(buffer);

        return true;
    }

    public static string Format(long version)
    {
        var buffer = new byte[_length];
        BinaryPrimitives.WriteInt64BigEndian(buffer, version);

        return Convert.ToBase64String(buffer);
    }
}
