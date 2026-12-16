using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer.Tools;

public class BinarySearchForm : Form
{
	public ExploreForm ExploreForm;

	private volatile bool InProgress;

	private volatile bool AbortOperation;

	private List<BinarySearchResult> SearchResults = new List<BinarySearchResult>();

	private GameArchiveFileInfo SelectedEntry;

	private int SelectedOffset = -1;

	private int SelectedLength;

	public static Setting BothDirectionsSetting = Settings.Register("BinarySearch.BothDirections", SettingType.Bool, false);

	public static Setting CaseSensitiveSetting = Settings.Register("BinarySearch.CaseSensitive", SettingType.Bool, false);

	public static Setting IgnoreFilterSetting = Settings.Register("BinarySearch.IgnoreFilter", SettingType.Bool, false);

	public static Setting IgnoreFilesSetting = Settings.Register("BinarySearch.IgnoreFiles", SettingType.String, "");

	public static Setting OnlyFilterSetting = Settings.Register("BinarySearch.OnlyFilter", SettingType.Bool, false);

	public static Setting OnlyFilesSetting = Settings.Register("BinarySearch.OnlyFiles", SettingType.String, "");

	private IContainer components;

	private FolderBrowserDialog FolderBrowserDialog;

	private SaveFileDialog SaveFileDialog;

	private StatusStrip MainStatusStrip;

	private ToolStripStatusLabel StatusLabel;

	private SplitContainer MainSplitContainer;

	private TextBox SearchOnlyTextBox;

	private CheckBox SearchOnlyCheckBox;

	private Button SearchSaveResultsButton;

	private TextBox SearchIgnoreTextBox;

	private CheckBox SearchIgnoreCheckBox;

	private CheckBox SearchBothDirectionsCheckBox;

	private CheckBox SearchCaseSensitiveCheckBox;

	private RadioButton SearchHexRadioButton;

	private RadioButton SearchTextRadioButton;

	private ListView SearchResultsListView;

	private ColumnHeader columnHeader1;

	private ColumnHeader columnHeader2;

	private Button SearchAbortButton;

	private Button SearchButton;

	private Label label3;

	private TextBox SearchTextBox;

	private Label FileInfoLabel;

	private CheckBox ShowLargeFileContentsCheckBox;

	private ComboBox DataHexLineCombo;

	private RadioButton DataTextRadio;

	private RadioButton DataHexRadio;

	private TextBox DataTextBox;

	public BinarySearchForm(ExploreForm exploreForm)
	{
		ExploreForm = exploreForm;
		InitializeComponent();
		Theme.Apply(this);
		string text = IgnoreFilesSetting.GetString();
		string text2 = OnlyFilesSetting.GetString();
		if (!string.IsNullOrEmpty(text))
		{
			SearchIgnoreTextBox.Text = text;
		}
		if (!string.IsNullOrEmpty(text2))
		{
			SearchOnlyTextBox.Text = text2;
		}
		SearchBothDirectionsCheckBox.Checked = BothDirectionsSetting.GetBool();
		SearchCaseSensitiveCheckBox.Checked = CaseSensitiveSetting.GetBool();
		SearchIgnoreCheckBox.Checked = IgnoreFilterSetting.GetBool();
		SearchOnlyCheckBox.Checked = OnlyFilterSetting.GetBool();
	}

	private void UpdateStatus(string text)
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					UpdateStatus(text);
				});
			}
			else
			{
				StatusLabel.Text = text;
			}
		}
		catch
		{
		}
	}

	private void SelectFile()
	{
		SelectFile(SelectedEntry, SelectedOffset, SelectedLength);
	}

	private void SelectFile(GameArchiveFileInfo file, int offset, int length)
	{
		SelectedEntry = file;
		SelectedOffset = offset;
		SelectedLength = length;
		if (file == null)
		{
			FileInfoLabel.Text = "[Nothing selected]";
			DataTextBox.Text = "[Select a search result]";
			return;
		}
		Cursor = Cursors.WaitCursor;
		string text = file.Attributes;
		if (!string.IsNullOrEmpty(text))
		{
			text = " (" + text + ")";
		}
		byte[] array = file.Archive.ExtractFile(file);
		int num = array?.Length ?? 0;
		FileInfoLabel.Text = file.Path + text + "  -  " + TextUtil.GetBytesReadable(num);
		if (ShowLargeFileContentsCheckBox.Checked || num < 524287)
		{
			DisplayFileContentsText(file, array, length, offset);
		}
		else
		{
			DataTextBox.Text = "[Filesize >512KB. Select the Show large files option to view its contents]";
		}
		Cursor = Cursors.Default;
	}

	private void DisplayFileContentsText(GameArchiveFileInfo file, byte[] data, int length, int offset)
	{
		if (data == null)
		{
			Cursor = Cursors.Default;
			DataTextBox.Text = "[Error extracting file! " + file.Name + "]";
			return;
		}
		int num = -1;
		int num2 = -1;
		int num3 = -1;
		if (DataHexRadio.Checked)
		{
			int num4 = int.Parse(DataHexLineCombo.Text);
			int num5 = data.Length / num4 + ((data.Length % num4 > 0) ? 1 : 0);
			StringBuilder stringBuilder = new StringBuilder();
			StringBuilder stringBuilder2 = new StringBuilder();
			StringBuilder stringBuilder3 = new StringBuilder();
			if (offset > 0)
			{
				num = offset / num4;
			}
			for (int i = 0; i < num5; i++)
			{
				int num6 = i * num4;
				int num7 = num6 + num4;
				stringBuilder.Clear();
				stringBuilder2.Clear();
				stringBuilder.AppendFormat("{0:X4}: ", num6);
				for (int j = num6; j < num7; j++)
				{
					if (j < data.Length)
					{
						byte b = data[j];
						stringBuilder.AppendFormat("{0:X2} ", b);
						if (char.IsControl((char)b))
						{
							stringBuilder2.Append(".");
						}
						else
						{
							stringBuilder2.Append(Encoding.ASCII.GetString(data, j, 1));
						}
					}
					else
					{
						stringBuilder.Append("   ");
						stringBuilder2.Append(" ");
					}
				}
				if (i == num)
				{
					num2 = stringBuilder3.Length;
				}
				stringBuilder3.AppendLine(stringBuilder.ToString() + "| " + stringBuilder2.ToString());
				if (i == num)
				{
					num3 = stringBuilder3.Length - 1;
				}
			}
			DataTextBox.Text = stringBuilder3.ToString();
		}
		else
		{
			string text = Encoding.UTF8.GetString(data);
			DataTextBox.Text = text;
			if (offset > 0)
			{
				num2 = offset;
				num3 = offset + length;
			}
		}
		if (num2 > 0 && num3 > 0)
		{
			DataTextBox.SelectionStart = num2;
			DataTextBox.SelectionLength = num3 - num2;
			DataTextBox.ScrollToCaret();
		}
	}

	private void Search()
	{
		if (InProgress)
		{
			return;
		}
		if (ExploreForm?.FileManagers == null)
		{
			MessageBoxEx.Show(this, "Please wait for the Explorer to initialise.");
			return;
		}
		if (SearchTextBox.Text.Length == 0)
		{
			MessageBoxEx.Show(this, "Please enter a search term.");
			return;
		}
		BothDirectionsSetting.Set(SearchBothDirectionsCheckBox.Checked);
		CaseSensitiveSetting.Set(SearchCaseSensitiveCheckBox.Checked);
		IgnoreFilterSetting.Set(SearchIgnoreCheckBox.Checked);
		IgnoreFilesSetting.Set(SearchIgnoreTextBox.Text);
		OnlyFilterSetting.Set(SearchOnlyCheckBox.Checked);
		OnlyFilesSetting.Set(SearchOnlyTextBox.Text);
		Settings.Save();
		string text = SearchTextBox.Text;
		bool flag = SearchHexRadioButton.Checked;
		bool casesen = SearchCaseSensitiveCheckBox.Checked | flag;
		bool bothdirs = SearchBothDirectionsCheckBox.Checked;
		string[] ignoreexts = null;
		string[] onlyexts = null;
		if (!casesen)
		{
			text = text.ToLowerInvariant();
		}
		if (SearchIgnoreCheckBox.Checked)
		{
			ignoreexts = SearchIgnoreTextBox.Text.Split(',');
			for (int i = 0; i < ignoreexts.Length; i++)
			{
				ignoreexts[i] = ignoreexts[i].Trim();
			}
		}
		if (SearchOnlyCheckBox.Checked)
		{
			onlyexts = SearchOnlyTextBox.Text.Split(',');
			for (int j = 0; j < onlyexts.Length; j++)
			{
				onlyexts[j] = onlyexts[j].Trim();
			}
		}
		int bytelen;
		byte[] searchbytes1;
		byte[] searchbytes2;
		if (flag)
		{
			if (text.Length < 2)
			{
				MessageBoxEx.Show(this, "Please enter at least one byte of hex (2 characters).");
				return;
			}
			try
			{
				bytelen = text.Length / 2;
				searchbytes1 = new byte[bytelen];
				searchbytes2 = new byte[bytelen];
				for (int k = 0; k < bytelen; k++)
				{
					searchbytes1[k] = Convert.ToByte(text.Substring(k * 2, 2), 16);
					searchbytes2[bytelen - k - 1] = searchbytes1[k];
				}
			}
			catch
			{
				MessageBoxEx.Show(this, "Please enter a valid hex string.");
				return;
			}
		}
		else
		{
			bytelen = text.Length;
			searchbytes1 = new byte[bytelen];
			searchbytes2 = new byte[bytelen];
			for (int l = 0; l < bytelen; l++)
			{
				searchbytes1[l] = (byte)text[l];
				searchbytes2[bytelen - l - 1] = searchbytes1[l];
			}
		}
		SearchTextBox.Enabled = false;
		SearchHexRadioButton.Enabled = false;
		SearchTextRadioButton.Enabled = false;
		SearchCaseSensitiveCheckBox.Enabled = false;
		SearchBothDirectionsCheckBox.Enabled = false;
		SearchIgnoreCheckBox.Enabled = false;
		SearchIgnoreTextBox.Enabled = false;
		SearchOnlyCheckBox.Enabled = false;
		SearchOnlyTextBox.Enabled = false;
		SearchButton.Enabled = false;
		SearchSaveResultsButton.Enabled = false;
		InProgress = true;
		AbortOperation = false;
		SearchResultsListView.VirtualListSize = 0;
		SearchResults.Clear();
		uint totfiles = 0u;
		uint curfile = 0u;
		List<GameArchive> scannedFiles = new List<GameArchive>();
		foreach (FileManager fileManager in ExploreForm.FileManagers)
		{
			scannedFiles.AddRange(fileManager.AllArchives);
		}
		Task.Run(() =>
		{
			DateTime now = DateTime.Now;
			int num = 0;
			for (int m = 0; m < scannedFiles.Count; m++)
			{
				GameArchive gameArchive = scannedFiles[m];
				totfiles += (uint)gameArchive.AllEntries.Count;
			}
			for (int n = 0; n < scannedFiles.Count; n++)
			{
				foreach (GameArchiveEntry allEntry in scannedFiles[n].AllEntries)
				{
					TimeSpan timeSpan = DateTime.Now - now;
					if (AbortOperation)
					{
						UpdateStatus(timeSpan.ToString("hh\\:mm\\:ss") + " - Search aborted.");
						InProgress = false;
						SearchComplete();
						return;
					}
					if (allEntry is GameArchiveFileInfo gameArchiveFileInfo)
					{
						curfile++;
						if (!gameArchiveFileInfo.IsArchive)
						{
							if (onlyexts != null)
							{
								bool flag2 = true;
								for (int num2 = 0; num2 < onlyexts.Length; num2++)
								{
									if (gameArchiveFileInfo.NameLower.EndsWith(onlyexts[num2]))
									{
										flag2 = false;
										break;
									}
								}
								if (flag2)
								{
									continue;
								}
							}
							if (ignoreexts != null)
							{
								bool flag3 = false;
								for (int num3 = 0; num3 < ignoreexts.Length; num3++)
								{
									if (gameArchiveFileInfo.NameLower.EndsWith(ignoreexts[num3]))
									{
										flag3 = true;
										break;
									}
								}
								if (flag3)
								{
									continue;
								}
							}
							BinarySearchForm binarySearchForm = this;
							InlineArray4<object> buffer = default;
							buffer[0] = timeSpan.ToString("hh\\:mm\\:ss");
							buffer[1] = curfile;
							buffer[2] = totfiles;
							buffer[3] = gameArchiveFileInfo.Path;
							binarySearchForm.UpdateStatus(string.Format("{0} - Searching {1}/{2} : {3}", (ReadOnlySpan<object?>)buffer));
							byte[] array = gameArchiveFileInfo.Archive.ExtractFile(gameArchiveFileInfo);
							if (array != null)
							{
								int num4 = 0;
								int num5 = 0;
								for (int num6 = 0; num6 < array.Length; num6++)
								{
									byte b = (casesen ? array[num6] : LowerCaseByte(array[num6]));
									byte b2 = searchbytes1[num4];
									byte b3 = searchbytes2[num5];
									num4 = ((b == b2) ? (num4 + 1) : 0);
									if (num4 == bytelen)
									{
										AddSearchResult(new BinarySearchResult(gameArchiveFileInfo, num6 - bytelen, bytelen));
										num++;
										num4 = 0;
									}
									if (bothdirs)
									{
										num5 = ((b == b3) ? (num5 + 1) : 0);
										if (num5 == bytelen)
										{
											AddSearchResult(new BinarySearchResult(gameArchiveFileInfo, num6 - bytelen, bytelen));
											num++;
											num5 = 0;
										}
									}
								}
							}
						}
					}
				}
			}
			TimeSpan timeSpan2 = DateTime.Now - now;
			UpdateStatus(timeSpan2.ToString("hh\\:mm\\:ss") + " - Search complete. " + num + " results found.");
			InProgress = false;
			SearchComplete();
		});
	}

	private void SearchComplete()
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					SearchComplete();
				});
				return;
			}
			SearchTextBox.Enabled = true;
			SearchHexRadioButton.Enabled = true;
			SearchTextRadioButton.Enabled = true;
			SearchCaseSensitiveCheckBox.Enabled = SearchTextRadioButton.Checked;
			SearchBothDirectionsCheckBox.Enabled = true;
			SearchIgnoreCheckBox.Enabled = true;
			SearchIgnoreTextBox.Enabled = SearchIgnoreCheckBox.Checked;
			SearchOnlyCheckBox.Enabled = true;
			SearchOnlyTextBox.Enabled = SearchOnlyCheckBox.Checked;
			SearchButton.Enabled = true;
			SearchSaveResultsButton.Enabled = true;
		}
		catch
		{
		}
	}

	private void AddSearchResult(BinarySearchResult result)
	{
		try
		{
			if (InvokeRequired)
			{
				Invoke(() =>
				{
					AddSearchResult(result);
				});
			}
			else
			{
				SearchResults.Add(result);
				SearchResultsListView.VirtualListSize = SearchResults.Count;
			}
		}
		catch
		{
		}
	}

	private byte LowerCaseByte(byte b)
	{
		if (b >= 65 && b <= 90)
		{
			b += 32;
		}
		return b;
	}

	private void BinarySearchForm_Load(object sender, EventArgs e)
	{
		DataHexLineCombo.Text = "16";
		DataTextBox.SetTabStopWidth(3);
	}

	private void SearchIgnoreCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		SearchIgnoreTextBox.Enabled = SearchIgnoreCheckBox.Checked;
		if (SearchIgnoreCheckBox.Checked)
		{
			SearchOnlyCheckBox.Checked = false;
		}
	}

	private void SearchOnlyCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		SearchOnlyTextBox.Enabled = SearchOnlyCheckBox.Checked;
		if (SearchOnlyCheckBox.Checked)
		{
			SearchIgnoreCheckBox.Checked = false;
		}
	}

	private void SearchButton_Click(object sender, EventArgs e)
	{
		Search();
	}

	private void SearchAbortButton_Click(object sender, EventArgs e)
	{
		AbortOperation = true;
	}

	private void SearchSaveResultsButton_Click(object sender, EventArgs e)
	{
		SaveFileDialog.FileName = "SearchResults.txt";
		if (SaveFileDialog.ShowDialog() != DialogResult.OK)
		{
			return;
		}
		string fileName = SaveFileDialog.FileName;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("Vanta Search Results for \"" + SearchTextBox.Text + "\"");
		stringBuilder.AppendLine("[File path], [Byte offset]");
		if (SearchResults != null)
		{
			foreach (BinarySearchResult searchResult in SearchResults)
			{
				stringBuilder.AppendLine(searchResult.FileEntry.Path + ", " + searchResult.Offset);
			}
		}
		File.WriteAllText(fileName, stringBuilder.ToString());
	}

	private void SearchResultsListView_RetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
	{
		ListViewItem listViewItem = new ListViewItem();
		if (e.ItemIndex < SearchResults.Count)
		{
			BinarySearchResult binarySearchResult = SearchResults[e.ItemIndex];
			listViewItem.Text = binarySearchResult.FileEntry.Name;
			listViewItem.SubItems.Add(binarySearchResult.Offset.ToString());
			listViewItem.Tag = binarySearchResult;
		}
		e.Item = listViewItem;
	}

	private void SearchResultsListView_SelectedIndexChanged(object sender, EventArgs e)
	{
		if (SearchResultsListView.SelectedIndices.Count == 1)
		{
			int num = SearchResultsListView.SelectedIndices[0];
			if (num >= 0 && num < SearchResults.Count)
			{
				BinarySearchResult binarySearchResult = SearchResults[num];
				SelectFile(binarySearchResult.FileEntry, binarySearchResult.Offset + 1, binarySearchResult.Length);
			}
			else
			{
				SelectFile(null, -1, 0);
			}
		}
		else
		{
			SelectFile(null, -1, 0);
		}
	}

	private void SearchResultsListView_ItemActivate(object sender, EventArgs e)
	{
		if (SearchResultsListView.SelectedIndices.Count == 1)
		{
			int num = SearchResultsListView.SelectedIndices[0];
			if (num >= 0 && num < SearchResults.Count)
			{
				GameArchiveFileInfo fileEntry = SearchResults[num].FileEntry;
				FileManager fileManager = ExploreForm.GetFileManager(fileEntry);
				Game game = fileManager.Game;
				string gameFolder = game.GameFolder;
				string gamePathPrefix = game.GamePathPrefix;
				MainListItem mainListItem = new MainListItem(fileEntry, gamePathPrefix, gameFolder, null);
				mainListItem.CacheDetails(ExploreForm, fileManager);
				ExploreForm.View(mainListItem);
			}
		}
	}

	private void DataHexLineCombo_SelectedIndexChanged(object sender, EventArgs e)
	{
		SelectFile();
	}

	private void DataHexRadio_CheckedChanged(object sender, EventArgs e)
	{
		SelectFile();
	}

	private void DataTextRadio_CheckedChanged(object sender, EventArgs e)
	{
	}

	private void ShowLargeFileContentsCheckBox_CheckedChanged(object sender, EventArgs e)
	{
		SelectFile();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && components != null)
		{
			components.Dispose();
		}
		base.Dispose(disposing);
	}

	private void InitializeComponent()
	{
		System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Vanta.Forms.Explorer.Tools.BinarySearchForm));
		this.FolderBrowserDialog = new System.Windows.Forms.FolderBrowserDialog();
		this.SaveFileDialog = new System.Windows.Forms.SaveFileDialog();
		this.MainStatusStrip = new System.Windows.Forms.StatusStrip();
		this.StatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
		this.MainSplitContainer = new System.Windows.Forms.SplitContainer();
		this.SearchOnlyTextBox = new System.Windows.Forms.TextBox();
		this.SearchOnlyCheckBox = new System.Windows.Forms.CheckBox();
		this.SearchSaveResultsButton = new System.Windows.Forms.Button();
		this.SearchIgnoreTextBox = new System.Windows.Forms.TextBox();
		this.SearchIgnoreCheckBox = new System.Windows.Forms.CheckBox();
		this.SearchBothDirectionsCheckBox = new System.Windows.Forms.CheckBox();
		this.SearchCaseSensitiveCheckBox = new System.Windows.Forms.CheckBox();
		this.SearchHexRadioButton = new System.Windows.Forms.RadioButton();
		this.SearchTextRadioButton = new System.Windows.Forms.RadioButton();
		this.SearchResultsListView = new System.Windows.Forms.ListView();
		this.columnHeader1 = new System.Windows.Forms.ColumnHeader();
		this.columnHeader2 = new System.Windows.Forms.ColumnHeader();
		this.SearchAbortButton = new System.Windows.Forms.Button();
		this.SearchButton = new System.Windows.Forms.Button();
		this.label3 = new System.Windows.Forms.Label();
		this.SearchTextBox = new System.Windows.Forms.TextBox();
		this.FileInfoLabel = new System.Windows.Forms.Label();
		this.ShowLargeFileContentsCheckBox = new System.Windows.Forms.CheckBox();
		this.DataHexLineCombo = new System.Windows.Forms.ComboBox();
		this.DataTextRadio = new System.Windows.Forms.RadioButton();
		this.DataHexRadio = new System.Windows.Forms.RadioButton();
		this.DataTextBox = new System.Windows.Forms.TextBox();
		this.MainStatusStrip.SuspendLayout();
		((System.ComponentModel.ISupportInitialize)this.MainSplitContainer).BeginInit();
		this.MainSplitContainer.Panel1.SuspendLayout();
		this.MainSplitContainer.Panel2.SuspendLayout();
		this.MainSplitContainer.SuspendLayout();
		base.SuspendLayout();
		this.SaveFileDialog.AddExtension = false;
		this.MainStatusStrip.Items.AddRange(this.StatusLabel);
		this.MainStatusStrip.Location = new System.Drawing.Point(0, 526);
		this.MainStatusStrip.Name = "MainStatusStrip";
		this.MainStatusStrip.Size = new System.Drawing.Size(824, 22);
		this.MainStatusStrip.TabIndex = 0;
		this.MainStatusStrip.Text = "MainStatusStrip";
		this.StatusLabel.Name = "StatusLabel";
		this.StatusLabel.Size = new System.Drawing.Size(809, 17);
		this.StatusLabel.Spring = true;
		this.StatusLabel.Text = "Initialising...";
		this.StatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
		this.MainSplitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
		this.MainSplitContainer.Location = new System.Drawing.Point(0, 0);
		this.MainSplitContainer.Name = "MainSplitContainer";
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchOnlyTextBox);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchOnlyCheckBox);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchSaveResultsButton);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchIgnoreTextBox);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchIgnoreCheckBox);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchBothDirectionsCheckBox);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchCaseSensitiveCheckBox);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchHexRadioButton);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchTextRadioButton);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchResultsListView);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchAbortButton);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchButton);
		this.MainSplitContainer.Panel1.Controls.Add(this.label3);
		this.MainSplitContainer.Panel1.Controls.Add(this.SearchTextBox);
		this.MainSplitContainer.Panel2.Controls.Add(this.FileInfoLabel);
		this.MainSplitContainer.Panel2.Controls.Add(this.ShowLargeFileContentsCheckBox);
		this.MainSplitContainer.Panel2.Controls.Add(this.DataHexLineCombo);
		this.MainSplitContainer.Panel2.Controls.Add(this.DataTextRadio);
		this.MainSplitContainer.Panel2.Controls.Add(this.DataHexRadio);
		this.MainSplitContainer.Panel2.Controls.Add(this.DataTextBox);
		this.MainSplitContainer.Size = new System.Drawing.Size(824, 526);
		this.MainSplitContainer.SplitterDistance = 274;
		this.MainSplitContainer.TabIndex = 1;
		this.SearchOnlyTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.SearchOnlyTextBox.Enabled = false;
		this.SearchOnlyTextBox.Location = new System.Drawing.Point(65, 95);
		this.SearchOnlyTextBox.Name = "SearchOnlyTextBox";
		this.SearchOnlyTextBox.Size = new System.Drawing.Size(206, 20);
		this.SearchOnlyTextBox.TabIndex = 80;
		this.SearchOnlyTextBox.Text = ".txt, .xml";
		this.SearchOnlyCheckBox.AutoSize = true;
		this.SearchOnlyCheckBox.Location = new System.Drawing.Point(7, 97);
		this.SearchOnlyCheckBox.Name = "SearchOnlyCheckBox";
		this.SearchOnlyCheckBox.Size = new System.Drawing.Size(50, 17);
		this.SearchOnlyCheckBox.TabIndex = 79;
		this.SearchOnlyCheckBox.Text = "Only:";
		this.SearchOnlyCheckBox.UseVisualStyleBackColor = true;
		this.SearchOnlyCheckBox.CheckedChanged += new System.EventHandler(this.SearchOnlyCheckBox_CheckedChanged);
		this.SearchSaveResultsButton.Enabled = false;
		this.SearchSaveResultsButton.Location = new System.Drawing.Point(175, 121);
		this.SearchSaveResultsButton.Name = "SearchSaveResultsButton";
		this.SearchSaveResultsButton.Size = new System.Drawing.Size(86, 22);
		this.SearchSaveResultsButton.TabIndex = 76;
		this.SearchSaveResultsButton.Text = "Save results...";
		this.SearchSaveResultsButton.UseVisualStyleBackColor = true;
		this.SearchSaveResultsButton.Click += new System.EventHandler(this.SearchSaveResultsButton_Click);
		this.SearchIgnoreTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.SearchIgnoreTextBox.Enabled = false;
		this.SearchIgnoreTextBox.Location = new System.Drawing.Point(65, 71);
		this.SearchIgnoreTextBox.Name = "SearchIgnoreTextBox";
		this.SearchIgnoreTextBox.Size = new System.Drawing.Size(206, 20);
		this.SearchIgnoreTextBox.TabIndex = 73;
		this.SearchIgnoreTextBox.Text = ".dat";
		this.SearchIgnoreCheckBox.AutoSize = true;
		this.SearchIgnoreCheckBox.Location = new System.Drawing.Point(7, 73);
		this.SearchIgnoreCheckBox.Name = "SearchIgnoreCheckBox";
		this.SearchIgnoreCheckBox.Size = new System.Drawing.Size(59, 17);
		this.SearchIgnoreCheckBox.TabIndex = 72;
		this.SearchIgnoreCheckBox.Text = "Ignore:";
		this.SearchIgnoreCheckBox.UseVisualStyleBackColor = true;
		this.SearchIgnoreCheckBox.CheckedChanged += new System.EventHandler(this.SearchIgnoreCheckBox_CheckedChanged);
		this.SearchBothDirectionsCheckBox.AutoSize = true;
		this.SearchBothDirectionsCheckBox.Location = new System.Drawing.Point(119, 49);
		this.SearchBothDirectionsCheckBox.Name = "SearchBothDirectionsCheckBox";
		this.SearchBothDirectionsCheckBox.Size = new System.Drawing.Size(96, 17);
		this.SearchBothDirectionsCheckBox.TabIndex = 71;
		this.SearchBothDirectionsCheckBox.Text = "Both directions";
		this.SearchBothDirectionsCheckBox.UseVisualStyleBackColor = true;
		this.SearchCaseSensitiveCheckBox.AutoSize = true;
		this.SearchCaseSensitiveCheckBox.Location = new System.Drawing.Point(7, 49);
		this.SearchCaseSensitiveCheckBox.Name = "SearchCaseSensitiveCheckBox";
		this.SearchCaseSensitiveCheckBox.Size = new System.Drawing.Size(94, 17);
		this.SearchCaseSensitiveCheckBox.TabIndex = 70;
		this.SearchCaseSensitiveCheckBox.Text = "Case-sensitive";
		this.SearchCaseSensitiveCheckBox.UseVisualStyleBackColor = true;
		this.SearchHexRadioButton.AutoSize = true;
		this.SearchHexRadioButton.Location = new System.Drawing.Point(172, 4);
		this.SearchHexRadioButton.Name = "SearchHexRadioButton";
		this.SearchHexRadioButton.Size = new System.Drawing.Size(44, 17);
		this.SearchHexRadioButton.TabIndex = 69;
		this.SearchHexRadioButton.Text = "Hex";
		this.SearchHexRadioButton.UseVisualStyleBackColor = true;
		this.SearchTextRadioButton.AutoSize = true;
		this.SearchTextRadioButton.Checked = true;
		this.SearchTextRadioButton.Location = new System.Drawing.Point(120, 4);
		this.SearchTextRadioButton.Name = "SearchTextRadioButton";
		this.SearchTextRadioButton.Size = new System.Drawing.Size(46, 17);
		this.SearchTextRadioButton.TabIndex = 68;
		this.SearchTextRadioButton.TabStop = true;
		this.SearchTextRadioButton.Text = "Text";
		this.SearchTextRadioButton.UseVisualStyleBackColor = true;
		this.SearchResultsListView.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.SearchResultsListView.Columns.AddRange(this.columnHeader1, this.columnHeader2);
		this.SearchResultsListView.FullRowSelect = true;
		this.SearchResultsListView.HideSelection = false;
		this.SearchResultsListView.Location = new System.Drawing.Point(3, 149);
		this.SearchResultsListView.MultiSelect = false;
		this.SearchResultsListView.Name = "SearchResultsListView";
		this.SearchResultsListView.Size = new System.Drawing.Size(268, 374);
		this.SearchResultsListView.TabIndex = 77;
		this.SearchResultsListView.UseCompatibleStateImageBehavior = false;
		this.SearchResultsListView.View = System.Windows.Forms.View.Details;
		this.SearchResultsListView.VirtualMode = true;
		this.SearchResultsListView.ItemActivate += new System.EventHandler(this.SearchResultsListView_ItemActivate);
		this.SearchResultsListView.RetrieveVirtualItem += new System.Windows.Forms.RetrieveVirtualItemEventHandler(this.SearchResultsListView_RetrieveVirtualItem);
		this.SearchResultsListView.SelectedIndexChanged += new System.EventHandler(this.SearchResultsListView_SelectedIndexChanged);
		this.columnHeader1.Text = "File";
		this.columnHeader1.Width = 182;
		this.columnHeader2.Text = "Offset";
		this.SearchAbortButton.Location = new System.Drawing.Point(82, 121);
		this.SearchAbortButton.Name = "SearchAbortButton";
		this.SearchAbortButton.Size = new System.Drawing.Size(75, 22);
		this.SearchAbortButton.TabIndex = 75;
		this.SearchAbortButton.Text = "Abort";
		this.SearchAbortButton.UseVisualStyleBackColor = true;
		this.SearchAbortButton.Click += new System.EventHandler(this.SearchAbortButton_Click);
		this.SearchButton.Location = new System.Drawing.Point(3, 121);
		this.SearchButton.Name = "SearchButton";
		this.SearchButton.Size = new System.Drawing.Size(75, 22);
		this.SearchButton.TabIndex = 74;
		this.SearchButton.Text = "Search";
		this.SearchButton.UseVisualStyleBackColor = true;
		this.SearchButton.Click += new System.EventHandler(this.SearchButton_Click);
		this.label3.AutoSize = true;
		this.label3.Location = new System.Drawing.Point(4, 6);
		this.label3.Name = "label3";
		this.label3.Size = new System.Drawing.Size(113, 13);
		this.label3.TabIndex = 78;
		this.label3.Text = "Search in archives for:";
		this.SearchTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.SearchTextBox.Location = new System.Drawing.Point(3, 25);
		this.SearchTextBox.Name = "SearchTextBox";
		this.SearchTextBox.Size = new System.Drawing.Size(268, 20);
		this.SearchTextBox.TabIndex = 67;
		this.FileInfoLabel.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.FileInfoLabel.AutoEllipsis = true;
		this.FileInfoLabel.Location = new System.Drawing.Point(2, 28);
		this.FileInfoLabel.Name = "FileInfoLabel";
		this.FileInfoLabel.Size = new System.Drawing.Size(541, 16);
		this.FileInfoLabel.TabIndex = 118;
		this.FileInfoLabel.Text = "[Nothing selected]";
		this.ShowLargeFileContentsCheckBox.AutoSize = true;
		this.ShowLargeFileContentsCheckBox.Location = new System.Drawing.Point(397, 5);
		this.ShowLargeFileContentsCheckBox.Name = "ShowLargeFileContentsCheckBox";
		this.ShowLargeFileContentsCheckBox.Size = new System.Drawing.Size(139, 17);
		this.ShowLargeFileContentsCheckBox.TabIndex = 117;
		this.ShowLargeFileContentsCheckBox.Text = "Show large file contents";
		this.ShowLargeFileContentsCheckBox.UseVisualStyleBackColor = true;
		this.ShowLargeFileContentsCheckBox.CheckedChanged += new System.EventHandler(this.ShowLargeFileContentsCheckBox_CheckedChanged);
		this.DataHexLineCombo.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
		this.DataHexLineCombo.FormattingEnabled = true;
		this.DataHexLineCombo.Items.AddRange("8", "16", "32");
		this.DataHexLineCombo.Location = new System.Drawing.Point(55, 3);
		this.DataHexLineCombo.Name = "DataHexLineCombo";
		this.DataHexLineCombo.Size = new System.Drawing.Size(49, 21);
		this.DataHexLineCombo.TabIndex = 114;
		this.DataHexLineCombo.SelectedIndexChanged += new System.EventHandler(this.DataHexLineCombo_SelectedIndexChanged);
		this.DataTextRadio.AutoSize = true;
		this.DataTextRadio.Location = new System.Drawing.Point(134, 4);
		this.DataTextRadio.Name = "DataTextRadio";
		this.DataTextRadio.Size = new System.Drawing.Size(46, 17);
		this.DataTextRadio.TabIndex = 115;
		this.DataTextRadio.Text = "Text";
		this.DataTextRadio.UseVisualStyleBackColor = true;
		this.DataTextRadio.CheckedChanged += new System.EventHandler(this.DataTextRadio_CheckedChanged);
		this.DataHexRadio.AutoSize = true;
		this.DataHexRadio.Checked = true;
		this.DataHexRadio.Location = new System.Drawing.Point(5, 4);
		this.DataHexRadio.Name = "DataHexRadio";
		this.DataHexRadio.Size = new System.Drawing.Size(44, 17);
		this.DataHexRadio.TabIndex = 113;
		this.DataHexRadio.TabStop = true;
		this.DataHexRadio.Text = "Hex";
		this.DataHexRadio.UseVisualStyleBackColor = true;
		this.DataHexRadio.CheckedChanged += new System.EventHandler(this.DataHexRadio_CheckedChanged);
		this.DataTextBox.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
		this.DataTextBox.Font = new System.Drawing.Font("Courier New", 8.25f, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
		this.DataTextBox.HideSelection = false;
		this.DataTextBox.Location = new System.Drawing.Point(3, 49);
		this.DataTextBox.Multiline = true;
		this.DataTextBox.Name = "DataTextBox";
		this.DataTextBox.ScrollBars = System.Windows.Forms.ScrollBars.Both;
		this.DataTextBox.Size = new System.Drawing.Size(540, 474);
		this.DataTextBox.TabIndex = 116;
		this.DataTextBox.Text = "[Select a search result]";
		this.DataTextBox.WordWrap = false;
		base.AutoScaleDimensions = new System.Drawing.SizeF(6f, 13f);
		base.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
		base.ClientSize = new System.Drawing.Size(824, 548);
		base.Controls.Add(this.MainSplitContainer);
		base.Controls.Add(this.MainStatusStrip);
		base.Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
		base.Name = "BinarySearchForm";
		this.Text = "Binary Search - Vanta";
		base.Load += new System.EventHandler(this.BinarySearchForm_Load);
		this.MainStatusStrip.ResumeLayout(false);
		this.MainStatusStrip.PerformLayout();
		this.MainSplitContainer.Panel1.ResumeLayout(false);
		this.MainSplitContainer.Panel1.PerformLayout();
		this.MainSplitContainer.Panel2.ResumeLayout(false);
		this.MainSplitContainer.Panel2.PerformLayout();
		((System.ComponentModel.ISupportInitialize)this.MainSplitContainer).EndInit();
		this.MainSplitContainer.ResumeLayout(false);
		base.ResumeLayout(false);
		base.PerformLayout();
	}
}
