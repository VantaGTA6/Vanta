using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Vanta.Forms.Explorer;
using Vanta.Forms.Themes;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Forms;

public class LangTests
{
	static string Pt(string s) => Lang.Translate(s, Lang.Portuguese);

	[Theory]
	[InlineData("pt", 500)]
	[InlineData("en", 150)]
	public void The_tables_are_well_formed(string language, int atLeast)
	{
		using var r = new StreamReader(typeof(Lang).Assembly.GetManifestResourceStream($"Languages.{language}.txt"));
		var seen = new HashSet<string>();
		int n = 0;
		foreach (var line in r.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0 && l[0] != '#'))
		{
			var parts = line.Split(" => ");
			Assert.True(parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0, line);
			Assert.True(seen.Add(parts[0]), "twice: " + parts[0]);
			Assert.Equal(Holes(parts[0]), Holes(parts[1]));
			n++;
		}
		Assert.True(n > atLeast);
		static string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Distinct().Order());
	}

	[Fact]
	public void Fixed_and_changing_texts_are_translated()
	{
		Assert.Equal("Personagens", Pt("Peds"));
		Assert.Equal("515 vídeos, 3:56:21 no total, 8.2 GB", Pt("515 videos, 3:56:21 in all, 8.2 GB"));
		Assert.Equal("Não foi possível ler: disk", Pt("Cannot read: disk"));
		Assert.Equal("prop_unknown_01", Pt("prop_unknown_01"));
		Assert.Equal("Peds", Lang.Translate("Peds", Lang.English));
		// text a file or a user supplies keeps its own words inside a translated sentence
		Assert.Equal("Abrindo Search...", Pt("Opening Search..."));
	}

	[Fact]
	public void The_lines_of_a_character_report_are_translated_part_by_part()
	{
		static string Line(string s) => Lang.Report(s, Lang.Portuguese);
		Assert.Equal("[Provisório] casaco: cs_ghost_jacketsuit_mr1_000_full - provisório (peça escolhida por: cabeça do próprio modelo; arquivo escolhido por: "
			+ "nível de detalhe 1 de 3 arquivos com o mesmo nome, por número de vértices (10807)); 1 malhas, 16687 triângulos; ossos próprios: 109 (109 acrescentados, 0 em comum com outra peça)",
			Line("[Provisional] outer: cs_ghost_jacketsuit_mr1_000_full - provisional (part chosen by the model's own head; entry chosen by "
			+ "LOD rank 1 of 3 same-name entries by vertex count (10807 vertices)); 1 geometries, 16687 triangles; own bones: 109 (109 added, 0 shared with another part)"));
		Assert.Equal("corpo mr1; escala do traje 0 (não aplicada)", Line("body fit mr1; outfit scale 0 (not applied)"));
		Assert.Equal("aviso: a_full: 1 influência(s) de vértice citam um osso que não existe no esqueleto (descartadas; o peso foi para a maior que ficou)",
			Line("warning: a_full: 1 vertex influence(s) name a bone that is in no skeleton (dropped; weight given to the largest kept influence)"));
		foreach (var same in new[] { "", "prop_unknown_01", "C:\\x\\y.glb", ")" }) Assert.Equal(same, Line(same));
		Assert.Equal("body fit mr1", Lang.Report("body fit mr1", Lang.English));
		Assert.Equal("cabeça", Lang.Slot("head", Lang.Portuguese));
		Assert.Equal("not_a_slot", Lang.Slot("not_a_slot", Lang.Portuguese));
		Assert.Equal("cabelo: beard_f1: 12 fios x 4 pontos (ligação por código c07, confiança 1, tabela exata); cor 2f94 (cor do traje)",
			Line("hair: beard_f1: 12 strands x 4 points (link by asset id c07, confidence 1, exact table); colour hair preset 2f94 (outfit strand colour)"));
	}

	[Theory]
	[InlineData("skeleton: 86 bones; 12 geometries, 900 triangles", "esqueleto: 86 ossos; 12 malhas, 900 triângulos")]
	[InlineData("part x_bumf_01 [bumf]: on bumper_f (game data, fit 0.91), replaces the body's bumper_f; 40 triangles", "peça x_bumf_01 [bumf]: em bumper_f (dados do jogo, encaixe 0.91), no lugar da original em bumper_f; 40 triângulos")]
	[InlineData("wheel_rf: collision disc r=0.355 m, mirrored, fit out 0.01 m wide 0.02 m", "wheel_rf: disco de colisão, raio 0.355 m, espelhada, afastada 0.01 m, alargada 0.02 m")]
	[InlineData("wheel_rf: collision disc r=0.355 m, mirrored", "wheel_rf: disco de colisão, raio 0.355 m, espelhada")]
	[InlineData("warning: game data: x_door: bone 1234 is not in the skeleton", "aviso: dados do jogo: x_door: o osso 1234 não está no esqueleto")]
	[InlineData("on bonnet (part kind, fit 0.60); replaces bonnet", "em bonnet (tipo da peça, encaixe 0.60); no lugar de bonnet")]
	[InlineData("Scenery: 751 objects of 542 models around 1548, 1263, 3.", "Cenário: 751 objetos de 542 modelos em volta de 1548, 1263, 3.")]
	[InlineData("shown: 77 entities in 2 rooms and 0 entity sets; 77 models placed, 0 as markers", "à mostra: 77 entidades em 2 salas e 0 conjuntos; 77 modelos posicionados, 0 como marcadores")]
	[InlineData("Left out to save memory: 40 smaller objects.", "Fora para poupar memória: 40 objetos menores.")]
	[InlineData("w_clip (WAPClip) on WAPClip of w_pistol [forced]; 300 triangles", "w_clip (WAPClip) em WAPClip de w_pistol [forçada]; 300 triângulos")]
	public void The_lines_of_vehicle_and_weapon_reports_are_translated(string line, string pt)
	{
		Assert.Equal(pt, Lang.Report(line, Lang.Portuguese));
		Assert.Equal(line, Lang.Report(line, Lang.English));
	}

	[Fact]
	public void Scene_panels_change_only_their_fixed_texts()
	{
		static string Exact(string s) => Lang.Exact(s, Lang.Portuguese);
		Assert.Equal("Posição:", Exact("Position:"));
		Assert.Equal("Objeto : prop_am_bench_22a", Exact("Entity : prop_am_bench_22a"));
		Assert.Equal("1520 resultados", Exact("1520 results"));
		Assert.Equal("Position:", Lang.Exact("Position:", Lang.English));
		Assert.Equal("5× Objeto : prop_bench", Exact("5× Entity : prop_bench"));
		foreach (var same in new[] { "-58.11392 m", "12 m", "prop_item_01 : 47", "Item_01", "Cannot read: x", "", null })
			Assert.Equal(same, Exact(same));
	}

	[Fact]
	public void The_map_tools_are_shown_in_English_too()
	{
		string En(string s) => Lang.Translate(s, Lang.English);
		Assert.Equal("Save project", En("Salvar projeto"));
		Assert.Equal("Map project opened. a.json", En("Projeto de mapa aberto. a.json"));
		Assert.Equal("Grid snap 1 m; angle snap off.", En("Snap à grade 1 m; snap de ângulo desligado."));
		Assert.Equal("a.json\r\nMoved: 1   Added: 2   Deleted: 3   Unchanged: 4", En("a.json\r\nMovidos: 1   Adicionados: 2   Excluídos: 3   Sem mudança: 4"));
		Assert.Equal("Salvar projeto", Pt("Salvar projeto"));
	}

	[Fact]
	public void Every_section_has_a_translation()
	{
		var groups = (Array)typeof(ExploreForm).GetField("SectionGroups", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
		var same = new HashSet<string> { "Scripts" }; // the same word in both languages
		int n = 0;
		foreach (Array g in groups)
			foreach (var s in g)
				foreach (var p in new[] { "Name", "Hint" })
				{
					var text = (string)s.GetType().GetProperty(p).GetValue(s);
					Assert.True(Pt(text) != text || same.Contains(text), text);
					n++;
				}
		Assert.True(n >= 28);
	}

	[Fact]
	public void The_setup_window_is_all_in_Portuguese()
	{
		foreach (var step in Integration.Index.IndexBuilder.Steps)
			Assert.True(Pt(step.Name) != step.Name, step.Name);
		foreach (var s in new[]
		{
			"[1/16] common.rpf: scan", "[1/16] common.rpf: names", "Finished.", "Not set (optional).", "Found names.json, map.", "Built: 16 archives and 12 tables.",
			"Not built yet. 0 of 16 archives and 0 of 12 tables built.", "3 of 16 archives and 1 of 12 tables built.", new Integration.Index.Gta6Indexer().Description,
		})
			Assert.True(Pt(s) != s, s);

		var english = new List<string>();
		Exception failed = null;
		var t = new Thread(() =>
		{
			string before = Lang.Current;
			try
			{
				Lang.Use(Lang.Portuguese);
				var type = typeof(Vanta.Forms.SetupWizard).GetNestedType("SetupWizardForm", BindingFlags.NonPublic);
				using var form = (Form)Activator.CreateInstance(type, new List<Vanta.Core.Engine.Game> { new GTA6Game() });
				var words = new Regex(@"\b(the|your|folder|with|and|is|of|not|index|game|required)\b", RegexOptions.IgnoreCase);
				void Walk(Control c)
				{
					// "uma pasta index ou map" is a folder name
					if (c is Form or Label or ButtonBase or GroupBox && words.IsMatch(c.Text.Replace("pasta index", ""))) english.Add(c.Text);
					foreach (Control child in c.Controls) Walk(child);
				}
				Walk(form);
			}
			catch (Exception e) { failed = e; }
			finally { Lang.Use(before); }
		});
		t.SetApartmentState(ApartmentState.STA);
		t.Start();
		t.Join();
		Assert.Null(failed);
		Assert.Empty(english);
	}

	[Theory]
	[InlineData("en", "pt-BR", "en")]
	[InlineData("pt", "en-US", "pt")]
	[InlineData("windows", "pt-BR", "pt")]
	[InlineData("windows", "de-DE", "en")]
	[InlineData(null, "pt-PT", "pt")]
	public void The_setting_picks_the_language(string setting, string windows, string expected)
		=> Assert.Equal(expected, Lang.Resolve(setting, new CultureInfo(windows)));

	[Fact]
	public void A_window_changes_language_and_back()
	{
		Exception failed = null;
		var t = new Thread(() =>
		{
			string before = Lang.Current;
			try
			{
				using var form = new Form { Text = "Videos - Vanta" };
				var status = new Label { Text = "Ready" };
				var strip = new ToolStrip();
				var menu = new ToolStripMenuItem("File");
				menu.DropDownItems.Add(new ToolStripMenuItem("Open...") { ToolTipText = "Save" });
				strip.Items.Add(menu);
				var list = new ListView { View = View.Details };
				list.Columns.Add("Name");
				list.Items.Add("Peds"); // data, not interface
				var search = new TextBox { PlaceholderText = "Filter this list", Text = "Search" };
				var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
				combo.Items.AddRange(new object[] { "Text", "16" });
				combo.SelectedIndex = 0;
				form.Controls.AddRange(new Control[] { status, strip, list, search, combo });

				Lang.Use(Lang.Portuguese);
				Lang.Apply(form);
				Assert.Equal("Vídeos - Vanta", form.Text);
				Assert.Equal("Pronto", status.Text);
				Assert.Equal("Arquivo", menu.Text);
				Assert.Equal("Abrir...", menu.DropDownItems[0].Text);
				Assert.Equal("Salvar", menu.DropDownItems[0].ToolTipText);
				Assert.Equal("Nome", list.Columns[0].Text);
				Assert.Equal("Peds", list.Items[0].Text);
				Assert.Equal("Filtrar esta lista", search.PlaceholderText);
				Assert.Equal("Search", search.Text);
				Assert.Equal("Texto", combo.GetItemText(combo.SelectedItem));
				Assert.Equal("Text", Lang.Source(combo));
				Assert.Equal("File", Lang.Source(menu));

				status.Text = "12 videos saved in X"; // set later by the code
				Assert.Equal("12 vídeos salvos em X", status.Text);

				Lang.Use(Lang.English);
				Lang.Apply(form);
				Assert.Equal("Videos - Vanta", form.Text);
				Assert.Equal("12 videos saved in X", status.Text);
				Assert.Equal("Open...", menu.DropDownItems[0].Text);
				Assert.Equal("Name", list.Columns[0].Text);
				Assert.Equal("Filter this list", search.PlaceholderText);
				Assert.Equal("Text", combo.GetItemText(combo.SelectedItem));
			}
			catch (Exception e) { failed = e; }
			finally { Lang.Use(before); }
		});
		t.SetApartmentState(ApartmentState.STA);
		t.Start();
		t.Join();
		if (failed != null) throw new Exception(failed.Message, failed);
	}

	[Fact]
	public void Messages_in_a_read_only_box_follow_the_language()
	{
		Exception failed = null;
		var t = new Thread(() =>
		{
			string before = Lang.Current;
			try
			{
				Lang.Use(Lang.Portuguese);
				using var form = new Form();
				var report = new TextBox { Multiline = true, ReadOnly = true };
				form.Controls.Add(report);
				Lang.FollowMessages(report);
				report.Text = "Playing mcs_1: 2 of 3 actors, 5 camera cuts, 12.5 s.\r\nno camera";
				Assert.Equal("Tocando mcs_1: 2 de 3 atores, 5 camera cuts, 12.5 s.\r\nsem câmera", report.Text);
				report.AppendText("\r\nCannot play the scene: disk");
				Assert.EndsWith("\r\nNão foi possível tocar a cena: disk", report.Text);

				Lang.Use(Lang.English);
				Lang.Apply(form);
				Assert.Equal("Playing mcs_1: 2 of 3 actors, 5 camera cuts, 12.5 s.\r\nno camera\r\nCannot play the scene: disk", report.Text);
				report.Text = "";
				Assert.Equal("", report.Text);
			}
			catch (Exception e) { failed = e; }
			finally { Lang.Use(before); }
		});
		t.SetApartmentState(ApartmentState.STA);
		t.Start();
		t.Join();
		if (failed != null) throw new Exception(failed.Message, failed);
	}

	[Fact]
	public void The_list_of_text_tables_changes_language_and_keeps_the_choice()
	{
		Exception failed = null;
		var t = new Thread(() =>
		{
			string before = Lang.Current;
			try
			{
				Lang.Use(Lang.English);
				using var form = new TextTablesForm();
				form.LoadTables([], "x");
				_ = form.Handle;
				var list = (ListBox)typeof(TextTablesForm).GetField("_tables", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
				_ = list.Handle;
				Assert.Equal("All tables (0)", list.GetItemText(list.Items[0]));
				Lang.Use(Lang.Portuguese);
				Lang.Apply(form);
				Assert.Equal("Todas as tabelas (0)", list.GetItemText(list.Items[0]));
				Assert.Equal(0, list.SelectedIndex);
			}
			catch (Exception e) { failed = e; }
			finally { Lang.Use(before); }
		});
		t.SetApartmentState(ApartmentState.STA);
		t.Start();
		t.Join();
		if (failed != null) throw new Exception(failed.Message, failed);
	}
}
