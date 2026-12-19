using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Validation;

namespace PWR.Tests;

[TestClass]
public sealed class DescriptiveTextRulesTests
{
    [TestMethod]
    public void LengthIsInclusiveAndPreservesOptionalAndMultilineText()
    {
        Assert.AreEqual(5000,DescriptiveTextRules.MaxCharacters);
        Assert.IsTrue(DescriptiveTextRules.IsValid(null));
        Assert.IsTrue(DescriptiveTextRules.IsValid(""));
        var text=new string('a',4998)+"\r\n";
        Assert.AreEqual(5000,DescriptiveTextRules.CharacterCount(text));
        Assert.IsTrue(DescriptiveTextRules.IsValid(text));
        DescriptiveTextRules.Validate(text,"Biography");
        Assert.IsFalse(DescriptiveTextRules.IsValid(text+" "));
        Assert.ThrowsExactly<ArgumentException>(()=>DescriptiveTextRules.Validate(text+" ","Biography"));
    }

    [TestMethod]
    public void CountingMatchesStandardUtf16TextLength()
    {
        string value=string.Concat(Enumerable.Repeat("😀",2500));
        Assert.AreEqual(5000,DescriptiveTextRules.CharacterCount(value));
        Assert.IsTrue(DescriptiveTextRules.IsValid(value));
        Assert.IsFalse(DescriptiveTextRules.IsValid(value+"😀"));
    }
}
