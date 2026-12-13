using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Assets;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

[TestClass]
public sealed class PreviewClashTests
{
    record BasePreview : Preview;

    sealed record DerivedPreview : BasePreview;

    sealed record OtherPreview : Preview;

    [TestMethod]
    public void TwoViewsOfOnePreviewTypeClashAndNameTheTypeAndBothViews()
    {
        var clash = PreviewClash.Of([("FirstView", typeof(BasePreview)), ("OtherView", typeof(BasePreview))]);

        clash.Should().Contain(nameof(BasePreview));
        clash.Should().Contain("FirstView");
        clash.Should().Contain("OtherView");
    }

    [TestMethod]
    public void UniquePreviewTypesAndNoViewsGiveNoClash()
    {
        PreviewClash.Of([("FirstView", typeof(BasePreview)), ("OtherView", typeof(OtherPreview))]).Should().BeNull();
        PreviewClash.Of([]).Should().BeNull();
    }

    [TestMethod]
    public void ViewsOfABaseAndADerivedPreviewTypeAreNoClash()
    {
        PreviewClash.Of([("BaseView", typeof(BasePreview)), ("DerivedView", typeof(DerivedPreview))]).Should().BeNull();
    }

    [TestMethod]
    public void AMissingInstallWinsOverTheClash()
    {
        var args = LaunchArgs.Parse(["--content", "/no/such/folder"]);

        var state = AssetBrowserState.Open(LaunchInstall.Assets(args), selectFirst: false, previewClash: "clash");

        state.Message.Should().Contain("content folder not found");
    }

    [TestMethod]
    public void TheClashOpensTheBrowserOnAMessageWithNoCategories()
    {
        var state = AssetBrowserState.Open(new FakeAssets(new ListedKind("sound")), previewClash: "clash");

        state.Message.Should().Be("clash");
        state.Categories.Should().BeEmpty();
    }
}
