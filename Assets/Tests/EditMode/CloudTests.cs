using System.Collections.Generic;
using NUnit.Framework;
using ReelEmpire.Core;

namespace ReelEmpire.Tests
{
    /// <summary>The cloud copy of the save (iCloud on iPhone, Google Play Games on Android) is never overwritten unasked.</summary>
    public class CloudTests
    {
        [Test]
        public void ANewPhoneContinuesAndANewerSaveIsOffered()
        {
            var cloud = new CloudMeta { SavedAt = 500, Stars = 12, Device = "ipad" };
            Assert.AreEqual(CloudStep.Adopt, CloudRules.Decide(false, cloud, "phone", 0));
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(false, null, "phone", 0));
            Assert.AreEqual(CloudStep.Offer, CloudRules.Decide(true, cloud, "phone", 100));
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, cloud, "phone", 500), "already taken or kept over");
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, cloud, "ipad", 0), "its own save");
        }

        [Test]
        public void AFreshGameNeverOverwritesTheCloudCopy()
        {
            // Android reads Google Play Games after launch: a reinstalled phone has begun a new game by then.
            var cloud = new CloudMeta { SavedAt = 500, Stars = 12, Device = "this-phone" };
            Assert.AreEqual(CloudStep.Offer, CloudRules.Decide(true, cloud, "this-phone", 0, fresh: true), "same phone after a reinstall: ask");
            Assert.AreEqual(CloudStep.Offer, CloudRules.Decide(true, cloud, "new-phone", 0, fresh: true), "a new phone: ask");
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, null, "new-phone", 0, fresh: true), "nothing saved yet: upload");
            Assert.AreEqual(CloudStep.Upload, CloudRules.Decide(true, cloud, "this-phone", 500, fresh: false), "once answered, this phone's game is the one kept");
        }

        [Test]
        public void TheSavedGameBoxRoundTrips()
        {
            var box = new Dictionary<string, string>
            {
                { "reelempire.save", "H4sIAAAA+/==" }, { "reelempire.meta", "1799999999.25|7|phone-a" }, { "odd", "tab\there\nnew\\line\r" }, { "empty", "" },
            };
            string text = CloudBox.Write(box);
            var back = new Dictionary<string, string> { { "stale", "x" } };
            CloudBox.Read(text, back);
            CollectionAssert.AreEquivalent(box, back);
            Assert.AreEqual(text, CloudBox.Write(back), "the same contents always give the same text");
            CloudBox.Read("", back);
            Assert.AreEqual(0, back.Count);
            CloudBox.Read("no tab here\n\tno name\n", back);
            Assert.AreEqual(0, back.Count, "lines that aren't name TAB value are skipped");
        }
    }
}
