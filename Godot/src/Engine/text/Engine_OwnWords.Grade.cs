namespace Refii.Text;

/// <summary>
/// THE COLOUR GRADING ROW'S WORDS: the in-game Graphics page's "Colour Grading" row, its explanation and
/// its four looks, in every culture <see cref="Cultures"/> states. Shared by every title; added to
/// <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The colour grading row's words, added to <paramref name="table"/>.</summary>
	private static Table WithGradeWords(Table table) => table
		.Add("REFII_SET_COLOUR_GRADING", "Colour Grading", "Étalonnage des couleurs", "Farbstimmung", "Gradazione colore",
			"Gradación de color", "Цветокоррекция", "Korekcja kolorów", "Barevné ladění", "Színkorrekció",
			"カラーグレーディング", "컬러 그레이딩", "色彩分級")
		.Add("REFII_SET_COLOUR_GRADING_DESC",
			"The picture's colour look: Original is as shipped, Natural calmer, Storybook warm and soft, Muted cool and dark. Modern look only; Classic keeps the original picture. In HDR, highlights above white are left alone.",
			"Ambiance colorée : Original tel que livré, Naturel calme, Conte de fées chaud, Atténué froid et sombre. Look moderne seulement ; le Classique reste inchangé. En HDR, les lumières au-delà du blanc restent intactes.",
			"Farbcharakter: Original wie ausgeliefert, Natürlich ruhiger, Märchenbuch warm, Gedämpft kühl und dunkel. Nur moderner Look; Klassisch behält das Originalbild. Bei HDR bleiben Lichter über Weiß unverändert.",
			"Aspetto cromatico: Originale com'è uscito, Naturale calmo, Fiaba caldo, Spento freddo e scuro. Solo look moderno; il Classico mantiene l'immagine originale. In HDR le luci oltre il bianco restano invariate.",
			"El aspecto de color: Original como salió, Natural más sereno, Cuento cálido y suave, Apagado frío y oscuro. Solo el aspecto moderno; el Clásico conserva la imagen original. En HDR, las luces sobre el blanco no cambian.",
			"Цветовой стиль: «Оригинал» как выпущен, «Естественный» спокойнее, «Сказка» тёплая и мягкая, «Приглушённый» холодный и тёмный. Только современный вид; классический не меняется. В HDR света выше белого не меняются.",
			"Kolorystyka: Oryginał jak wydany, Naturalny spokojniejszy, Baśń ciepła i miękka, Przygaszony chłodny i ciemny. Tylko wygląd nowoczesny; klasyczny zostaje bez zmian. W HDR światła ponad biel bez zmian.",
			"Barevný vzhled: Originál tak, jak vyšel, Přirozený klidnější, Pohádka teplá a měkká, Tlumený chladný a tmavý. Jen moderní vzhled; klasický zůstává původní. V HDR zůstanou světla nad bílou beze změny.",
			"Színvilág: Eredeti, ahogy megjelent, Természetes nyugodt, Mesekönyv meleg, Visszafogott hűvös és sötét. Csak modern megjelenésnél; a Klasszikus az eredeti kép. HDR-ben a fehér feletti fények változatlanok.",
			"画面の色合い：オリジナルは発売時のまま、ナチュラルは落ち着いた色、ストーリーブックは暖かくやわらかく、ミュートは寒色で暗め。モダン表示のみ。クラシックは元の画面のまま。HDRでは白より明るい部分は変わりません。",
			"화면 색감: 원본은 출시 그대로, 자연스러움은 차분함, 동화책은 따뜻하고 부드러움, 톤 다운은 차갑고 어둡습니다. 모던 룩 전용이며 클래식 룩은 원본 화면을 유지합니다. HDR에서 흰색 이상의 밝은 부분은 그대로입니다.",
			"畫面色彩：原始為發行時的樣子，自然較平靜，故事書溫暖柔和，柔暗偏冷偏暗。僅限現代外觀；經典外觀維持原畫面。HDR 下高於白色的亮部維持不變。")
		.Add("REFII_SET_COLOUR_GRADING_ORIGINAL", "Original", "Original", "Original", "Originale", "Original", "Оригинал",
			"Oryginał", "Originál", "Eredeti", "オリジナル", "원본", "原始")
		.Add("REFII_SET_COLOUR_GRADING_NATURAL", "Natural", "Naturel", "Natürlich", "Naturale", "Natural", "Естественный",
			"Naturalny", "Přirozený", "Természetes", "ナチュラル", "자연스러움", "自然")
		.Add("REFII_SET_COLOUR_GRADING_STORYBOOK", "Storybook", "Conte de fées", "Märchenbuch", "Fiaba", "Cuento", "Сказка",
			"Baśń", "Pohádka", "Mesekönyv", "ストーリーブック", "동화책", "故事書")
		.Add("REFII_SET_COLOUR_GRADING_MUTED", "Muted", "Atténué", "Gedämpft", "Spento", "Apagado", "Приглушённый",
			"Przygaszony", "Tlumený", "Visszafogott", "落ち着いた色", "톤 다운", "柔暗");
}
