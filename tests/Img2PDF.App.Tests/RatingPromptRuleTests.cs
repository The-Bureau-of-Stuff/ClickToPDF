using Img2PDF.App.ViewModels;

namespace Img2PDF.App.Tests;

// Gavin's rule of 2026-10-31: an error holds the rating prompt back for the rest of the session,
// but skipping a file (unsupported or already added) isn't an error.
public class RatingPromptRuleTests
{
    // No dispatcher: these calls never touch the UI thread.
    private static MainViewModel NewViewModel() => new(dispatcherQueue: null!);

    [Fact]
    public void Error_HoldsBackThePrompt_EvenAfterALaterCleanAdd()
    {
        MainViewModel viewModel = NewViewModel();

        viewModel.ReportError("Disk full");
        viewModel.ReportSkippedFiles([], []);

        Assert.True(viewModel.HasErrorsThisSession);
    }

    [Fact]
    public void UnsupportedFileSkipped_DoesNotHoldBackThePrompt()
    {
        MainViewModel viewModel = NewViewModel();

        viewModel.ReportSkippedFiles(["notes.txt"], []);

        Assert.False(viewModel.HasErrorsThisSession);
    }

    [Fact]
    public void OnlyDuplicatesSkipped_DoesNotHoldBackThePrompt()
    {
        MainViewModel viewModel = NewViewModel();

        viewModel.ReportSkippedFiles([], ["photo.jpg"]);

        Assert.False(viewModel.HasErrorsThisSession);
    }
}
