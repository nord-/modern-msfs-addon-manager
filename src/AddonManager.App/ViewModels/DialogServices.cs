using System.Windows.Media;

namespace AddonManager.App.ViewModels;

/// <summary>
/// What the view models need from Windows: <c>Confirm(caption, text, defaultNo)</c> asks Yes or No in the app's own dialog (No is preselected for a question that cannot be undone), <c>LoadImage</c> loads a thumbnail (or <c>null</c>),
/// <c>PickImage</c> opens the open-file dialog for an image (<c>null</c> on cancel), and <c>OpenLink</c> opens a link in the browser (it may throw).
/// </summary>
public sealed record DialogServices(
    Func<string, string, bool, Task<bool>> Confirm,
    Func<string?, Task<ImageSource?>> LoadImage,
    Func<string?> PickImage,
    Action<string> OpenLink)
{
    /// <summary>Loads a card's image, or the automatic one when the image is gone or cannot be read; <c>null</c> (the placeholder) when neither
    /// loads. Never throws: the next board tries again.</summary>
    public async Task<ImageSource?> LoadCardImageAsync(string? path, string? automaticPath)
    {
        var image = await TryLoadAsync(path).ConfigureAwait(false);
        return image is null && automaticPath != path ? await TryLoadAsync(automaticPath).ConfigureAwait(false) : image;
    }

    /// <summary>Loads one image, or <c>null</c> when there is none or it cannot be loaded.</summary>
    public async Task<ImageSource?> TryLoadAsync(string? path)
    {
        if (path is null)
            return null;
        try
        {
            return await LoadImage(path).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
