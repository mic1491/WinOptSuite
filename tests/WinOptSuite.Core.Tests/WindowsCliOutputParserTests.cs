using WinOptSuite.Core.Services;
using Xunit;

namespace WinOptSuite.Core.Tests;

public sealed class WindowsCliOutputParserTests
{
    [Fact]
    public void ParsePowerCfgAcDcIndices_EnglishWindows_ExtractsExactValues()
    {
        const string sample = """
            Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)
              Subgroup GUID: 4f971e89-eebd-4455-a8de-9e59040e7347  (Power buttons and lid)
                Power Setting GUID: 5ca83367-6e45-459f-a27b-476b1d01c936  (Lid close action)
                  Possible Setting Index: 000
                  Possible Setting Friendly Name: Do nothing
                  Possible Setting Index: 001
                  Possible Setting Friendly Name: Sleep
                  Possible Setting Index: 002
                  Possible Setting Friendly Name: Hibernate
                Current AC Power Setting Index: 0x00000001
                Current DC Power Setting Index: 0x00000002
            """;

        var (ac, dc) = WindowsCliOutputParser.ParsePowerCfgAcDcIndices(sample);
        Assert.Equal(1, ac);
        Assert.Equal(2, dc);
    }

    [Fact]
    public void ParsePowerCfgAcDcIndices_TraditionalChineseWindows_ExtractsExactValues()
    {
        const string sample = """
            電源配置 GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (平衡)
              子群組 GUID: 238c9fa8-0aad-41ed-83f4-97be242c8f20  (睡眠)
                電源設定 GUID: 29f6c1db-86da-48c5-9fdb-f2b67b1f44da  (在經過下列時間後睡眠)
                  最小可能設定: 0x00000000
                  最大可能設定: 0xffffffff
                  目前 AC 電源設定索引: 0x00000708
                  目前 DC 電源設定索引: 0x00000384
            """;

        var (ac, dc) = WindowsCliOutputParser.ParsePowerCfgAcDcIndices(sample);
        Assert.Equal(1800, ac);
        Assert.Equal(900, dc);
    }

    [Fact]
    public void ParsePowerCfgAcDcIndices_JapaneseWindows_ExtractsExactValues()
    {
        const string sample = """
            電源設定の GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (バランス)
              サブグループの GUID: 2a737441-1930-4402-8d77-b2bebba308a3  (USB 設定)
                現在の AC 電源設定インデックス: 0x00000001
                現在の DC 電源設定インデックス: 0x00000000
            """;

        var (ac, dc) = WindowsCliOutputParser.ParsePowerCfgAcDcIndices(sample);
        Assert.Equal(1, ac);
        Assert.Equal(0, dc);
    }

    [Fact]
    public void ParsePowerCfgAcDcIndices_UnknownLocale_FallsBackToLastTwoHex8Lines()
    {
        const string sample = """
            Paramètre minimal : 0x00000000
            Paramètre maximal : 0xffffffff
            Index actuel secteur : 0x0000000a
            Index actuel batterie : 0x00000005
            """;

        var (ac, dc) = WindowsCliOutputParser.ParsePowerCfgAcDcIndices(sample);
        Assert.Equal(10, ac);
        Assert.Equal(5, dc);
    }

    [Theory]
    [InlineData("Receive Window Auto-Tuning Level    : restricted\n", "restricted")]
    [InlineData("接收視窗自動微調層級               : disabled\n", "disabled")]
    [InlineData("受信ウィンドウ自動チューニング レベル : highlyrestricted\n", "highlyrestricted")]
    [InlineData("未知語系欄位 ： experimental\n", "experimental")]
    [InlineData("", "normal")]
    public void ParseNetshTcpAutoTuningLevel_WorksAcrossLocales(string output, string expected)
    {
        Assert.Equal(expected, WindowsCliOutputParser.ParseNetshTcpAutoTuningLevel(output));
    }

    [Fact]
    public void ParseWevtutilXmlEvents_ParsesMultipleEventsRegardlessOfLocale()
    {
        const string xml = """
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-Kernel-Power' />
                <EventID>41</EventID>
                <Level>1</Level>
                <TimeCreated SystemTime='2027-01-01T10:15:30.0000000Z' />
              </System>
              <EventData>
                <Data Name='BugcheckCode'>278</Data>
                <Data Name='PowerButtonTimestamp'>0</Data>
              </EventData>
            </Event>
            <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>
              <System>
                <Provider Name='Microsoft-Windows-WHEA-Logger' />
                <EventID>18</EventID>
                <Level>2</Level>
                <TimeCreated SystemTime='2027-01-01T08:00:00.0000000Z' />
              </System>
              <EventData>
                <Data Name='ErrorSource'>Machine Check Exception</Data>
              </EventData>
            </Event>
            """;

        var events = WindowsCliOutputParser.ParseWevtutilXmlEvents(xml);
        Assert.Equal(2, events.Count);
        Assert.Equal("Microsoft-Windows-Kernel-Power", events[0].Source);
        Assert.Equal(41, events[0].EventId);
        Assert.Equal("Critical", events[0].Level);
        Assert.Contains("BugcheckCode=278", events[0].Message);

        Assert.Equal("Microsoft-Windows-WHEA-Logger", events[1].Source);
        Assert.Equal(18, events[1].EventId);
        Assert.Equal("Error", events[1].Level);
    }
}
