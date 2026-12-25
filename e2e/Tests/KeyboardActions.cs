using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Methy.E2E.Tests;

/// <summary>What a visitor without a mouse does: tab to a control, then type or press Enter.</summary>
public static class KeyboardActions
{
    public static async Task PressWithKeyboardAsync(this IPage page, AriaRole role, string name)
    {
        var control = page.GetByRole(role, new() { Name = name, Exact = true });
        await Expect(control).ToBeEnabledAsync();
        await page.TabToAsync(control, name);
        await page.Keyboard.PressAsync("Enter");
    }

    public static Task PressWithKeyboardAsync(this IPage page, string button) =>
        page.PressWithKeyboardAsync(AriaRole.Button, button);

    public static async Task TypeWithKeyboardAsync(this IPage page, string field, string text)
    {
        var input = page.Locator(field);
        await Expect(input).ToBeVisibleAsync();
        await page.TabToAsync(input, field);
        await page.Keyboard.TypeAsync(text);
    }

    private static async Task TabToAsync(this IPage page, ILocator target, string name)
    {
        const string hasFocus = "element => element === document.activeElement";
        for (var tab = 0; tab < 20 && !await target.EvaluateAsync<bool>(hasFocus); tab++)
        {
            await page.Keyboard.PressAsync("Tab");
        }

        Assert.True(await target.EvaluateAsync<bool>(hasFocus), $"The keyboard never reaches \"{name}\".");
    }
}
