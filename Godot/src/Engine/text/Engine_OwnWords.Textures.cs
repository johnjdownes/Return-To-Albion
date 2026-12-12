namespace Refii.Text;

/// <summary>
/// THE TEXTURE COMPARISON'S WORDS: the Controls row of the compare key and its notices
/// (<see cref="Refii.Textures.Engine_TexCompare"/>), in every culture <see cref="Cultures"/> states.
/// Shared by every title; added to <see cref="Shared"/>.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The texture comparison's words, added to <paramref name="table"/>.</summary>
	private static Table WithTextureWords(Table table) => table
		.Add("REFII_CONTROLS_KEY_COMPARE_ENHANCED_TEXTURES", "Compare enhanced textures", "Comparer les textures améliorées",
			"Verbesserte Texturen vergleichen", "Confronta le texture migliorate", "Comparar texturas mejoradas",
			"Сравнить улучшенные текстуры", "Porównaj ulepszone tekstury", "Porovnat vylepšené textury",
			"Javított textúrák összehasonlítása", "強化テクスチャを比較", "개선된 텍스처 비교", "比較強化材質貼圖")
		.Add("REFII_TEXCOMPARE", "Texture comparison", "Comparaison des textures", "Texturvergleich", "Confronto texture",
			"Comparación de texturas", "Сравнение текстур", "Porównanie tekstur", "Porovnání textur", "Textúra-összehasonlítás",
			"テクスチャ比較", "텍스처 비교", "材質貼圖比較")
		.Add("REFII_TEXCOMPARE_ORIGINAL", "Showing the original textures. The switch settles over several seconds.",
			"Textures d'origine affichées. Le changement se fait en quelques secondes.",
			"Originaltexturen werden angezeigt. Der Wechsel dauert einige Sekunden.",
			"Texture originali visibili. Il cambio si completa in alcuni secondi.",
			"Mostrando las texturas originales. El cambio se completa en unos segundos.",
			"Показаны исходные текстуры. Переключение займёт несколько секунд.",
			"Wyświetlane są oryginalne tekstury. Przełączenie potrwa kilka sekund.",
			"Zobrazeny jsou původní textury. Přepnutí potrvá několik sekund.",
			"Az eredeti textúrák láthatók. Az átváltás néhány másodpercig tart.",
			"元のテクスチャを表示中です。切り替えには数秒かかります。",
			"원본 텍스처를 표시합니다. 전환에는 몇 초가 걸립니다.",
			"正在顯示原始材質貼圖，切換需要數秒。")
		.Add("REFII_TEXCOMPARE_ENHANCED", "Showing the enhanced textures. The switch settles over several seconds.",
			"Textures améliorées affichées. Le changement se fait en quelques secondes.",
			"Verbesserte Texturen werden angezeigt. Der Wechsel dauert einige Sekunden.",
			"Texture migliorate visibili. Il cambio si completa in alcuni secondi.",
			"Mostrando las texturas mejoradas. El cambio se completa en unos segundos.",
			"Показаны улучшенные текстуры. Переключение займёт несколько секунд.",
			"Wyświetlane są ulepszone tekstury. Przełączenie potrwa kilka sekund.",
			"Zobrazeny jsou vylepšené textury. Přepnutí potrvá několik sekund.",
			"A javított textúrák láthatók. Az átváltás néhány másodpercig tart.",
			"強化テクスチャを表示中です。切り替えには数秒かかります。",
			"개선된 텍스처를 표시합니다. 전환에는 몇 초가 걸립니다.",
			"正在顯示強化材質貼圖，切換需要數秒。")
		.Add("REFII_TEXCOMPARE_UNAVAILABLE", "Texture enhancement is off, so there is nothing to compare.",
			"L'amélioration des textures est désactivée : rien à comparer.",
			"Die Texturverbesserung ist aus, es gibt nichts zu vergleichen.",
			"Il miglioramento delle texture è disattivato: niente da confrontare.",
			"La mejora de texturas está desactivada, no hay nada que comparar.",
			"Улучшение текстур выключено, сравнивать нечего.",
			"Ulepszanie tekstur jest wyłączone, nie ma czego porównywać.",
			"Vylepšování textur je vypnuté, není co porovnávat.",
			"A textúrajavítás ki van kapcsolva, nincs mit összehasonlítani.",
			"テクスチャ強化がオフのため、比較できるものがありません。",
			"텍스처 개선이 꺼져 있어 비교할 대상이 없습니다.",
			"材質貼圖強化已關閉，沒有可比較的內容。")
		.Add("REFII_TEXCOMPARE_NEEDS_VULKAN",
			"The comparison needs the Vulkan renderer: Settings, Display, Advanced Display, Graphics API.",
			"La comparaison nécessite le moteur Vulkan : Paramètres, Affichage, Affichage avancé, API graphique.",
			"Der Vergleich braucht den Vulkan-Renderer: Einstellungen, Anzeige, Erweiterte Anzeige, Grafik-API.",
			"Il confronto richiede il renderer Vulkan: Impostazioni, Schermo, Schermo avanzato, API grafica.",
			"La comparación necesita el renderizador Vulkan: Ajustes, Pantalla, Pantalla avanzada, API gráfica.",
			"Для сравнения нужен рендерер Vulkan: Настройки, Экран, Расширенные настройки экрана, Графический API.",
			"Porównanie wymaga renderera Vulkan: Ustawienia, Ekran, Zaawansowane ustawienia ekranu, API graficzne.",
			"Porovnání vyžaduje renderer Vulkan: Nastavení, Zobrazení, Pokročilé zobrazení, Grafické API.",
			"Az összehasonlításhoz Vulkan megjelenítő kell: Beállítások, Megjelenítés, Speciális megjelenítés, Grafikus API.",
			"比較にはVulkanレンダラーが必要です：設定、ディスプレイ、詳細ディスプレイ、グラフィックスAPI。",
			"비교하려면 Vulkan 렌더러가 필요합니다: 설정, 디스플레이, 고급 디스플레이, 그래픽 API.",
			"比較需要使用 Vulkan 轉譯器：設定、顯示、進階顯示、圖形 API。");
}
