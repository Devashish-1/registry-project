using System;
using System.Text;
using Registry.Core.Models;
using Registry.Parser;
using Xunit;

namespace Registry.Tests;

public class UnitTest1
{
    [Fact]
    public void TestDwordValueFormatting()
    {
        byte[] data = BitConverter.GetBytes(42);
        string result = RegistryParser.GetValueDataAsString((uint)RegistryValueType.REG_DWORD, data);
        Assert.Equal("42", result);
    }

    [Fact]
    public void TestStringValueFormatting()
    {
        byte[] data = Encoding.Unicode.GetBytes("ForensicInvestigation\0");
        string result = RegistryParser.GetValueDataAsString((uint)RegistryValueType.REG_SZ, data);
        Assert.Equal("ForensicInvestigation", result);
    }

    [Fact]
    public void TestMultiStringValueFormatting()
    {
        byte[] data = Encoding.Unicode.GetBytes("First\0Second\0Third\0\0");
        string result = RegistryParser.GetValueDataAsString((uint)RegistryValueType.REG_MULTI_SZ, data);
        Assert.Equal("First | Second | Third", result);
    }
}
