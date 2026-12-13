using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenSettlers.Assets;
using OpenSettlers.Launch;

namespace OpenSettlers.Tests;

/// <summary>The asset browser's state on a fake assets port: no install on disk.</summary>
[TestClass]
public sealed class AssetBrowserStateTests
{
    static Asset Item(string kind, string name, Func<Preview>? load = null) =>
        new()
        {
            Kind = kind,
            File = $"x/{name}",
            Name = name,
            Load = load ?? (() => new NotePreview { Summary = $"preview of {name}" }),
        };

    static AssetBrowserState Open(params IAssetKind[] kinds) => AssetBrowserState.Open(new FakeAssets(kinds));

    [TestMethod]
    public void APortWithNoUsableDataGivesOneMessageAndNoCategories()
    {
        var state = AssetBrowserState.Open(LaunchInstall.Assets(LaunchArgs.Parse(["--content", "/no/such/folder"])));

        state
            .Message.Should()
            .Be(
                $"content folder not found: {System.IO.Path.GetFullPath("/no/such/folder")} ({LaunchInstall.HowToGive})"
            );
        state.Categories.Should().BeEmpty();
    }

    [TestMethod]
    public void TwoKindsOfOneNameOpenTheBrowserOnAMessageThatNamesIt()
    {
        var state = Open(new ListedKind("text", Item("text", "a")), new ListedKind("text", Item("text", "b")));

        state.Message.Should().Contain("\"text\"");
        state.Categories.Should().BeEmpty();
    }

    [TestMethod]
    public void KindsOfUniqueNamesOpenTheBrowserWithNoMessage()
    {
        var state = Open(new ListedKind("text"), new ListedKind("palette"));

        state.Message.Should().BeNull();
    }

    [TestMethod]
    public void APreviewClashShowsItsMessageAndNoCategories()
    {
        var state = AssetBrowserState.Open(
            new FakeAssets(new ListedKind("text")),
            previewClash: "two preview views draw X"
        );

        state.Message.Should().Be("two preview views draw X");
        state.Categories.Should().BeEmpty();
    }

    [TestMethod]
    public void TheCategoriesAreTheKindsByNameAndTheFirstIsSelectedWithItsFirstAsset()
    {
        var state = Open(new ListedKind("text", Item("text", "a")), new ListedKind("palette", Item("palette", "p")));

        state.Categories.ToList().Should().Equal(["palette", "text"]);
        state.SelectedKind.Should().Be("palette");
        state.SelectedAsset!.Name.Should().Be("p");
        state.Message.Should().BeNull();
    }

    [TestMethod]
    public void SelectingAKindListsItsAssetsInTheOrderTheKindGaveThem()
    {
        var state = Open(
            new ListedKind("text", Item("text", "a")),
            new ListedKind("sound", Item("sound", "02.SND"), Item("sound", "10.SND"))
        );

        state.SelectKind("sound");

        state.Assets.Select(a => a.Name).ToList().Should().Equal(["02.SND", "10.SND"]);
        state.SelectedAsset!.Name.Should().Be("02.SND");
    }

    [TestMethod]
    public void SelectingAnAssetShowsItsPreview()
    {
        var state = Open(new ListedKind("text", Item("text", "a"), Item("text", "b")));

        state.SelectAsset(1);

        state.SelectedAsset!.Name.Should().Be("b");
        state.Preview!.Summary.Should().Be("preview of b");
        state.Failure.Should().BeNull();
    }

    [TestMethod]
    public void AFailedAssetShowsItsReasonInPlaceOfAPreview()
    {
        var empty = Item("sound", "01.SND", () => throw new InvalidDataException("the file is empty"));

        var state = Open(new ListedKind("sound", empty));

        state.Preview.Should().BeNull();
        state.Failure.Should().Contain("empty");
    }

    [TestMethod]
    public void AFailedAssetDoesNotStopTheNextSelection()
    {
        var empty = Item("sound", "01.SND", () => throw new InvalidDataException("the file is empty"));
        var state = Open(new ListedKind("sound", empty, Item("sound", "02.SND")));

        state.SelectAsset(1);

        state.Preview.Should().NotBeNull();
        state.Failure.Should().BeNull();
    }

    [TestMethod]
    public void AKindThatCannotListItsAssetsShowsANoticeAndNoAssets()
    {
        var state = Open(new ListedKind("broken") { ListingFails = new IOException("cannot list") });

        state.Assets.Should().BeEmpty();
        state.Notice.Should().Contain("cannot list");
        state.SelectedAsset.Should().BeNull();
    }

    [TestMethod]
    public void AProgrammingErrorWhileLoadingAPreviewIsNotShownAsAFailure()
    {
        var bug = Item("sprite", "A", () => throw new IndexOutOfRangeException("reader bug"));

        FluentActions
            .Invoking(() => Open(new ListedKind("sprite", bug)))
            .Should()
            .ThrowExactly<IndexOutOfRangeException>();
    }

    [TestMethod]
    public void AnAssetThatThrowsLeavesNoPreviewOrFailureOfThePreviousAsset()
    {
        var failed = Item("text", "f", () => throw new InvalidDataException("bad"));
        var bug = Item("text", "bug", () => throw new IndexOutOfRangeException("reader bug"));
        var state = Open(new ListedKind("text", Item("text", "a"), failed, bug));

        FluentActions.Invoking(() => state.SelectAsset(2)).Should().ThrowExactly<IndexOutOfRangeException>();
        state.SelectedAsset.Should().BeSameAs(bug);
        state.Preview.Should().BeNull();
        state.Failure.Should().BeNull();

        state.SelectAsset(1);
        FluentActions.Invoking(() => state.SelectAsset(2)).Should().ThrowExactly<IndexOutOfRangeException>();
        state.Failure.Should().BeNull();
    }

    [TestMethod]
    public void AKindThatThrowsWhileListingLeavesNoAssetsOfThePreviousKind()
    {
        var buggy = new ListedKind("buggy") { ListingFails = new IndexOutOfRangeException("bug") };
        var state = Open(new ListedKind("a", Item("a", "x")), buggy);

        FluentActions.Invoking(() => state.SelectKind("buggy")).Should().ThrowExactly<IndexOutOfRangeException>();
        state.SelectedKind.Should().Be("buggy");
        state.Assets.Should().BeEmpty();
        state.SelectedAsset.Should().BeNull();
        state.Preview.Should().BeNull();
        state.Notice.Should().BeNull();

        state.SelectKind("a");
        state.SelectedAsset!.Name.Should().Be("x");
    }

    [TestMethod]
    public void OpeningWithoutTheFirstSelectionLeavesItToTheCaller()
    {
        var buggy = new ListedKind("buggy") { ListingFails = new IndexOutOfRangeException("bug") };
        var state = AssetBrowserState.Open(new FakeAssets(buggy), false);

        state.SelectedKind.Should().BeNull();
        FluentActions
            .Invoking(() => state.SelectKind(state.Categories[0]))
            .Should()
            .ThrowExactly<IndexOutOfRangeException>();
        state.SelectedKind.Should().Be("buggy");
    }

    [TestMethod]
    public void SelectingAnUnknownKindOrAssetChangesNothing()
    {
        var state = Open(new ListedKind("text", Item("text", "a")));

        state.SelectKind("nope");
        state.SelectAsset(5);

        state.SelectedKind.Should().Be("text");
        state.SelectedAsset!.Name.Should().Be("a");
    }

    [TestMethod]
    public void AKindThatListsNoAssetsShowsANotice()
    {
        var state = Open(new ListedKind("unrecovered"));

        state.Notice.Should().Be("no unrecovered assets");
    }
}
