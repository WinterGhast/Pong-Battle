using System.Text;

public static class ChecksumHelper
{
    public static byte CalculateChecksum(string text)
    {
        byte checksum = 0;
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        foreach (byte b in bytes)
        {
            checksum ^= b;
        }
        return checksum;
    }
}