namespace Refii.Text;

/// <summary>
/// FIRST PERSON'S WORDS: the Back wheel's wedge (First Person while in third person, Third Person while in first)
/// and the keyboard action's name in the controls page, in every culture <see cref="Cultures"/> states. Shared by
/// every title; added to <see cref="Shared"/>.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>First person's words, added to <paramref name="table"/>.</summary>
	private static Table WithFirstPersonWords(Table table) => table
		.Add("REFII_FIRST_PERSON", "First Person", "Première personne", "Ego-Perspektive", "Prima persona",
			"Primera persona", "Первое лицо", "Pierwsza osoba", "První osoba", "Belső nézet", "一人称視点", "1인칭 시점",
			"第一人稱")
		.Add("REFII_THIRD_PERSON", "Third Person", "Troisième personne", "Third-Person", "Terza persona",
			"Tercera persona", "Третье лицо", "Trzecia osoba", "Třetí osoba", "Külső nézet", "三人称視点", "3인칭 시점",
			"第三人稱")
		.Add("REFII_CONTROLS_KEY_TOGGLE_FIRST_PERSON", "First / third person", "Première / troisième personne",
			"Ego / Third-Person", "Prima / terza persona", "Primera / tercera persona", "Первое / третье лицо",
			"Pierwsza / trzecia osoba", "První / třetí osoba", "Belső / külső nézet", "一人称 / 三人称", "1인칭 / 3인칭",
			"第一人稱 / 第三人稱");
}
