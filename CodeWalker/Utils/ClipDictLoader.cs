using CodeWalker.GameFiles;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;

namespace CodeWalker.Utils
{
    /// <summary>
    /// Loads clip dictionaries (.ycd / .ycd.xml) from anywhere on disk, for use in the ped and model viewers.
    /// </summary>
    public static class ClipDictLoader
    {
        private const uint Rsc7Magic = 0x37435352;
        private const int YcdVersion = 46;

        public static string GetDictName(string path)
        {
            var name = Path.GetFileName(path).ToLowerInvariant();
            if (name.EndsWith(".xml")) name = name.Substring(0, name.Length - 4);
            if (name.EndsWith(".ycd")) name = name.Substring(0, name.Length - 4);
            return name;
        }

        /// <summary>Loads a clip dictionary. Throws if the file is missing, invalid or contains no clips.</summary>
        public static YcdFile Load(string path)
        {
            byte[] data;
            if (path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                var doc = new XmlDocument();
                doc.Load(path);
                if (doc.DocumentElement?.Name != "ClipDictionary")
                {
                    throw new Exception("This XML file isn't a clip dictionary (.ycd.xml).");
                }
                data = XmlMeta.GetYcdData(doc); //build the real resource, so it's the same as loading a .ycd
            }
            else
            {
                data = File.ReadAllBytes(path);
            }

            if ((data == null) || (data.Length < 16) || (BitConverter.ToUInt32(data, 0) != Rsc7Magic))
            {
                throw new Exception("This file isn't a valid .ycd resource.");
            }

            var name = GetDictName(path);
            JenkIndex.Ensure(name);

            var fe = RpfFile.CreateResourceFileEntry(ref data, 0);
            if (fe.Version != YcdVersion)
            {
                throw new Exception("Unexpected resource version " + fe.Version.ToString() + ", .ycd should be " + YcdVersion.ToString() + ".");
            }
            data = ResourceBuilder.Decompress(data);
            fe.Name = name + ".ycd";
            fe.NameLower = fe.Name;
            fe.NameHash = JenkHash.GenHash(fe.NameLower);
            fe.ShortNameHash = JenkHash.GenHash(name);
            fe.Path = path;

            var ycd = new YcdFile(fe);
            ycd.Load(data, fe);
            if (ycd.LoadException != null) throw new Exception(ycd.LoadException);
            if ((ycd.ClipMapEntries == null) || (ycd.ClipMapEntries.Length == 0))
            {
                throw new Exception("This clip dictionary doesn't contain any clips.");
            }
            ycd.Loaded = true;
            return ycd;
        }

        /// <summary>Lets the user choose a clip dictionary file. Returns null if cancelled or if it couldn't be loaded.</summary>
        public static YcdFile Browse(IWin32Window owner)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Load clip dictionary";
                ofd.Filter = "Clip dictionaries|*.ycd;*.ycd.xml|All files|*.*";
                if (ofd.ShowDialog(owner) != DialogResult.OK) return null;
                try
                {
                    var ycd = Load(ofd.FileName);
                    WarnEmptyTimeRanges(owner, ycd);
                    return ycd;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(owner, "Unable to load " + ofd.FileName + ":\n" + ex.Message, "Load clip dictionary");
                    return null;
                }
            }
        }

        private static void WarnEmptyTimeRanges(IWin32Window owner, YcdFile ycd)
        {
            var names = ycd.ClipMapEntries
                .Select(c => c?.Clip as ClipAnimation)
                .Where(c => (c != null) && ClipAnimation.IsTimeRangeEmpty(c.StartTime, c.EndTime))
                .Select(c => c.ShortName).ToArray();
            if (names.Length == 0) return;
            MessageBox.Show(owner, "These clips have StartTime and EndTime set to 0:\n" + string.Join("\n", names.Take(10)) +
                "\n\nCodeWalker will preview the whole animation, but it might not play in game.\n" +
                "Set EndTime to the animation duration and Rate to 1, then export again.", "Clip time range is empty");
        }

        /// <summary>Puts a "..." button at the right hand side of a combo box, shrinking the combo box to fit.</summary>
        public static Button AddBrowseButton(ComboBox combo, EventHandler onClick)
        {
            const int width = 28;
            combo.Width -= width + 2;
            var button = new Button
            {
                Name = "ClipDictBrowseButton",
                Text = "...",
                Anchor = (combo.Anchor & ~AnchorStyles.Left) | AnchorStyles.Right,
                Bounds = new Rectangle(combo.Right + 2, combo.Top - 1, width, combo.Height + 2),
                TabIndex = combo.TabIndex,
                UseVisualStyleBackColor = true
            };
            button.Click += onClick;
            combo.Parent.Controls.Add(button);
            return button;
        }
    }
}
