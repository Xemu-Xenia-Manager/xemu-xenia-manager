using XeniaManager.BigScreen.Utilities;

namespace XeniaManager.Tests.BigScreen;

[TestFixture]
public class SelectionHelperTests
{
    [Test]
    public void MoveSelectionWrapped_FromLastItem_SelectsFirst()
    {
        List<TestSelectable> items = CreateItems(4, 3);

        int selectedIndex = SelectionHelper.MoveSelectionWrapped(items, 1);

        Assert.That(selectedIndex, Is.EqualTo(0));
        Assert.That(items.Select(item => item.IsSelected), Is.EqualTo([true, false, false, false]));
    }

    [Test]
    public void MoveSelectionWrapped_FromFirstItem_WithNegativeStep_SelectsWrappedIndex()
    {
        List<TestSelectable> items = CreateItems(8, 0);

        int selectedIndex = SelectionHelper.MoveSelectionWrapped(items, -5);

        Assert.That(selectedIndex, Is.EqualTo(3));
        Assert.That(items[3].IsSelected, Is.True);
    }

    [Test]
    public void MoveSelectionWrapped_WithoutSelection_SelectsFirstItem()
    {
        List<TestSelectable> items = CreateItems(3);

        int selectedIndex = SelectionHelper.MoveSelectionWrapped(items, -1);

        Assert.That(selectedIndex, Is.EqualTo(0));
        Assert.That(items[0].IsSelected, Is.True);
    }

    private static List<TestSelectable> CreateItems(int count, int? selectedIndex = null)
    {
        return Enumerable.Range(0, count)
            .Select(index => new TestSelectable
            {
                IsSelected = index == selectedIndex
            })
            .ToList();
    }

    private sealed class TestSelectable : ISelectable
    {
        public bool IsSelected { get; set; }
    }
}