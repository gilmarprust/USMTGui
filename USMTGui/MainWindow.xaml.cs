using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Xml;
using System.Xml.Schema;

namespace USMTGui
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private string architecture;

        public MainWindow()
        {
            InitializeComponent();
            
            if (Environment.Is64BitOperatingSystem) { architecture = "amd64"; }
            else { architecture = "x86"; }


        }
        private async void button_Click(object sender, RoutedEventArgs e)
        {
            //CopyUSMTDir();
            //await Task.Run(() => { GenerateXmlFile(@".\USMT\amd64", @".\USMT\files_amd64.xml"); });
            //await Task.Run(() => { GenerateXmlFile(@".\USMT\x86", @".\USMT\files_x86.xml"); });

            await Task.Run(() => { CheckUSMTFiles(); });

        }
        /// <summary>
        /// Copy USMT files to application directory from Windows Kits.
        /// </summary>
        private void CopyUSMTDir()
        {
            string usmtdir = @"C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\User State Migration Tool";
            if (Directory.Exists(usmtdir))
            {
                Task copy = CopyDirectory(usmtdir, @".\USMT\");
                copy.ConfigureAwait(false);
            }
            else
            {
                Console.WriteLine("Windows Kit not installed.");
            }
        }
        /// <summary>
        /// 
        /// </summary>
        private async Task CopyDirectory(string sourceDir, string destinationDir)
        {
            Directory.CreateDirectory(destinationDir);
            DirectoryInfo dir = new DirectoryInfo(sourceDir);

            foreach (FileInfo file in dir.GetFiles())
            {
                using (FileStream sourceStream = File.Open(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    using (FileStream destinationStream = File.Create(Path.Combine(destinationDir, Path.GetFileName(file.FullName))))
                    {
                        await sourceStream.CopyToAsync(destinationStream);
                    }
                }
            }
            foreach (DirectoryInfo subDir in dir.GetDirectories())
            {
                string newdestinationDir = Path.Combine(destinationDir, subDir.Name);
                await CopyDirectory(subDir.FullName, newdestinationDir);
            }
        }
        /// <summary>
        /// Checks if all USMT files exist in the application directory.
        /// </summary>
        private bool CheckUSMTFiles()
        {
            bool result = false;
            if (File.Exists(@".\USMT\" + "files_" + architecture + ".xml"))
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(@".\USMT\" + "files_" + architecture + ".xml");
                XmlNodeList file = doc.GetElementsByTagName("File");
                foreach (XmlNode fileNode in file)
                {
                    string fileName = fileNode.InnerXml;
                    if(!String.IsNullOrEmpty(fileName))
                    {
                        if(!File.Exists(fileName))
                        {
                            MessageBox.Show(String.Format("'{0}' not found.", fileName));
                        }
                    }
                }
            }
            else
            {
                Console.WriteLine("xml file not found.");
            }
            return result;
        }
        /// <summary>
        /// Generate Files.xml from usmt files.
        /// </summary>
        private void GenerateXmlFile(string dir, string outputxml)
        {
            if (Directory.Exists(dir))
            {
                //string[] files = Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories).Select(p => Path.GetFileName(p)).ToArray();
                string[] files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories);
                if (files.Length > 0)
                {
                    XmlDocument xml = new XmlDocument();
                    XmlElement usmtdir = xml.CreateElement("USMTDir");
                    foreach(string file in files)
                    {
                        XmlElement filenode = xml.CreateElement("File");
                        filenode.InnerText = file;
                        usmtdir.AppendChild(filenode);
                    }
                    xml.AppendChild(usmtdir);
                    xml.Save(outputxml);
                }
            }
        }
        
        private void loadXml()
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(@".\USMT\" + "files_" + architecture + ".xml");

            XmlNodeList files = doc.GetElementsByTagName("File");
            foreach (XmlNode fileNode in files)
            {
                MessageBox.Show(fileNode.InnerXml);
            }
            
        }
        
    }
}
