namespace Refii.Text;

/// <summary>
/// THE SHOP'S NEW WORDS: the stats page's caption when its lines are compared with what the hero
/// has equipped, in every culture <see cref="Cultures"/> states. Shared by every title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The shop's words, added to <paramref name="table"/>.</summary>
	private static Table WithShopWords(Table table) => table
		.Add("REFII_SHOP_STATS_COMPARED", "Stats — compared with {0}", "Stats — comparées à {0}",
			"Werte — im Vergleich zu {0}", "Statistiche — confronto con {0}", "Estadísticas — comparadas con {0}",
			"Характеристики — сравнение с {0}", "Statystyki — w porównaniu z {0}", "Statistiky — srovnání s {0}",
			"Értékek — összehasonlítva: {0}", "ステータス — {0} と比較", "능력치 — {0}와(과) 비교",
			"屬性 — 與 {0} 比較");
}
