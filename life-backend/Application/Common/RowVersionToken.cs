using System.Buffers.Binary;

namespace Life.Application.Common;

public static class RowVersionToken
{
    public static string Format(uint rowVersion)
    {
        var buffer = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(buffer, rowVersion);

        return Convert.ToBase64String(buffer);
    }
}
