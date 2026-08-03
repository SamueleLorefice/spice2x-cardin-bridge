namespace Spice2x.Api.Tests;

/// <summary>
/// Independent RC4 stream helper used by the fake server to decrypt requests and encrypt
/// responses. It intentionally mirrors the streaming semantics of the real protocol
/// (single keystream spanning request then response on one connection) rather than reusing
/// the library's implementation, so the tests cross-validate the client's cipher.
/// </summary>
internal sealed class TestRc4
{
    private readonly byte[] _s = new byte[256];
    private int _i;
    private int _j;

    public TestRc4(byte[] key)
    {
        for (int k = 0; k < 256; k++)
            _s[k] = (byte)k;
        int j = 0;
        for (int k = 0; k < 256; k++)
        {
            j = (j + _s[k] + key[k % key.Length]) & 0xFF;
            (_s[k], _s[j]) = (_s[j], _s[k]);
        }
    }

    public byte Next()
    {
        _i = (_i + 1) & 0xFF;
        _j = (_j + _s[_i]) & 0xFF;
        (_s[_i], _s[_j]) = (_s[_j], _s[_i]);
        return _s[(_s[_i] + _s[_j]) & 0xFF];
    }

    public void Xor(Span<byte> data)
    {
        for (int k = 0; k < data.Length; k++)
            data[k] ^= Next();
    }
}