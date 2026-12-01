using Content.Shared._Inferus.Speech.Accents;
using NUnit.Framework;

namespace Content.Tests.Shared._Inferus;

[TestFixture, TestOf(typeof(DuneAccentSystem))]
public sealed class DuneAccentHyphenateTest
{
    [TestCase("person", "per-son")]
    [TestCase("hello", "hel-lo")]
    [TestCase("friend", "fri-end")]
    [TestCase("thing", "thin-g")]
    [TestCase("Dune", "Du-ne")]
    [TestCase("table", "ta-ble")]
    [TestCase("good", "go-od")]
    [TestCase("approach", "ap-proach")]
    [TestCase("Friend", "Fri-end")]
    [TestCase("HELLO", "HEL-LO")]
    [TestCase("psst", "psst")]
    [TestCase("hungry", "hun-gry")]
    [TestCase("scared", "sca-red")]
    [TestCase("don't", "don't")]
    public void Hyphenate(string word, string expected)
    {
        Assert.That(DuneAccentSystem.Hyphenate(word), Is.EqualTo(expected));
    }
}
