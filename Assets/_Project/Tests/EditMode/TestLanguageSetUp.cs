using NullSpace.Core;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Every test in this namespace runs with the UI language in memory only, starting at English (the copy most tests
    /// assert). The player's PlayerPrefs language (shared by every Editor of the product; the user's is Chinese) is
    /// never read or written by tests; a test that switches language switches the in-memory one (2026-11-29).
    /// </summary>
    [SetUpFixture]
    public class TestLanguageSetUp
    {
        [OneTimeSetUp]
        public void InMemoryEnglish() => UiText.UseInMemoryLanguage(UiLanguage.English);

        [OneTimeTearDown]
        public void Release() => UiText.ReleaseInMemoryLanguage();
    }
}
