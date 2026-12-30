using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml;

namespace CodeWalker.Properties {
    
    
    // This class allows you to handle specific events on the settings class:
    //  The SettingChanging event is raised before a setting's value is changed.
    //  The PropertyChanged event is raised after a setting's value is changed.
    //  The SettingsLoaded event is raised after the setting values are loaded.
    //  The SettingsSaving event is raised before the setting values are saved.
    public sealed partial class Settings {
        
        public Settings() {
            KeepSettingsFromPreviousVersion();
        }
        
        /// <summary>
        /// .NET stores user settings in a separate folder for each program version (and each exe), so without this
        /// they would all go back to defaults after an update. This needs to be done before anything reads the settings.
        /// </summary>
        private void KeepSettingsFromPreviousVersion() {
            try {
                if (SettingsUpgraded) return;
                
                Upgrade(); //copies settings from the newest previous version of this exe, if there was one
                
                if (GetPreviousVersion("GTAFolder") == null) {
                    ImportFromOtherInstall(); //first run of this exe, or CodeWalker was moved to another folder
                }
                
                SettingsUpgraded = true;
                Save();
            }
            catch (Exception ex) {
                Debug.WriteLine("Unable to keep previous settings: " + ex.ToString()); //just use the defaults
            }
        }
        
        private void ImportFromOtherInstall() {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "dexyfex_software");
            if (!Directory.Exists(root)) return;
            
            var files = Directory.GetFiles(root, "user.config", SearchOption.AllDirectories).OrderByDescending(f => File.GetLastWriteTimeUtc(f));
            foreach (var file in files) {
                if (ImportFrom(file)) return;
            }
        }
        
        private bool ImportFrom(string file) {
            XmlNodeList nodes;
            try {
                var doc = new XmlDocument();
                doc.Load(file);
                nodes = doc.SelectNodes("//userSettings/CodeWalker.Properties.Settings/setting");
                var gtafolder = nodes.Cast<XmlElement>().FirstOrDefault(n => n.GetAttribute("name") == "GTAFolder")?["value"]?.InnerText;
                if (string.IsNullOrEmpty(gtafolder) || !Directory.Exists(gtafolder)) return false; //nothing useful in this one
            }
            catch {
                return false; //unreadable file, try the next one
            }
            
            foreach (XmlElement node in nodes) {
                try {
                    var name = node.GetAttribute("name");
                    var prop = Properties[name];
                    var value = node["value"];
                    if ((prop == null) || (value == null) || (name == "SettingsUpgraded")) continue;
                    var text = (prop.SerializeAs == SettingsSerializeAs.Xml) ? value.InnerXml : value.InnerText;
                    this[name] = new SettingsPropertyValue(prop) { SerializedValue = text }.PropertyValue;
                }
                catch { } //skip values that aren't valid any more
            }
            return true;
        }
        
        [UserScopedSetting()]
        [DefaultSettingValue("False")]
        public bool SettingsUpgraded {
            get { return (bool)this["SettingsUpgraded"]; }
            set { this["SettingsUpgraded"] = value; }
        }
        
        public new void Reset() {
            base.Reset();
            SettingsUpgraded = true; //otherwise the old settings would come back on the next start
            Save();
        }
    }
}
