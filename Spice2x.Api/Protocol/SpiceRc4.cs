namespace Spice2x.Api.Protocol;

/// <summary>
/// Stateful RC4 stream used by spice2x. The keystream is continuous across a given
/// connection: the request payload is xored with the keystream, then the response is
/// xored with the following keystream bytes. It is therefore a single instance per
/// connection that advances as data is processed.
/// </summary>
internal sealed class SpiceRc4
{
    private readonly byte[] _s = new byte[256];
    private int _i;
    private int _j;

    public SpiceRc4(byte[] key)
    {
        if (key.Length == 0)
            throw new ArgumentException("RC4 key must not be empty.", nameof(key));

        for (int k = 0; k < 256; k++)
            _s[k] = (byte)k;

        int j = 0;
        for (int k = 0; k < 256; k++)
        {
            j = (j + _s[k] + key[k % key.Length]) & 0xFF;
            (_s[k], _s[j]) = (_s[j], _s[k]);
        }
    }

    public SpiceRc4(string key)
        : this(System.Text.Encoding.UTF8.GetBytes(key))
    {
    }

    /// <summary>Returns the next keystream byte and advances the internal state.</summary>
    public byte NextByte()
    {
        _i = (_i + 1) & 0xFF;
        _j = (_j + _s[_i]) & 0xFF;
        (_s[_i], _s[_j]) = (_s[_j], _s[_i]);
        return _s[(_s[_i] + _s[_j]) & 0xFF];
    }

    /// <summary>Xors <paramref name="data"/> in place with the next keystream bytes.</summary>
    public void Xor(Span<byte> data)
    {
        for (int k = 0; k < data.Length; k++)
            data[k] ^= NextByte();
    }
}