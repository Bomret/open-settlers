using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.MapView.Panels;

namespace OpenSettlers.Tests.Panels;

[TestClass]
public sealed class NoticeTests
{
    [TestMethod]
    public void TheTextShowsForTenSecondsAndANewOneStartsThemAgain()
    {
        var notice = new Notice();
        notice.Text.Should().Be("");

        notice.Show("Saved to slot 1.");
        notice.Update(seconds: 9.5);
        notice.Text.Should().Be("Saved to slot 1.");

        notice.Show("Saved to slot 2.");
        notice.Update(seconds: 9.5);
        notice.Text.Should().Be("Saved to slot 2.");

        notice.Update(seconds: 0.5);
        notice.Text.Should().Be("");
    }
}
