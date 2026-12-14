namespace Refii.Text;

/// <summary>
/// THE PARALLAX QUALITY ROW'S WORDS: the in-game Graphics page's "Parallax Quality" row, its
/// explanation and its four values, in every culture <see cref="Cultures"/> states. Shared by every
/// title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The parallax quality row's words, added to <paramref name="table"/>.</summary>
	private static Table WithParallaxWords(Table table) => table
		.Add("REFII_SET_PARALLAX_QUALITY", "Parallax Quality", "Qualité du relief", "Reliefqualität", "Qualità del rilievo",
			"Calidad del relieve", "Качество рельефа", "Jakość reliefu", "Kvalita reliéfu", "Domborzat minősége",
			"視差の品質", "시차 품질", "視差品質")
		.Add("REFII_SET_PARALLAX_QUALITY_DESC",
			"How close-up relief looks. Offset is the original look; POM lets near relief hide far relief; POM + Shadow adds sun shadow in it. Needs height maps. Modern look only; not Low, Ultra Low or Mobile.",
			"L'aspect du relief de près. Décalage est le look d'origine ; POM cache le relief lointain ; POM + ombre ajoute l'ombre du soleil. Exige les cartes de hauteur. Look moderne seulement ; ni Bas, Très bas, ni Mobile.",
			"Wie Relief aus der Nähe aussieht. Versatz ist der ursprüngliche Look; POM verdeckt fernes Relief; POM + Schatten fügt Sonnenschatten hinzu. Braucht Höhenkarten. Nur moderner Look; nicht Niedrig, Sehr niedrig, Mobil.",
			"Come appare il rilievo da vicino. Scostamento è il look originale; POM nasconde il rilievo lontano; POM + ombra aggiunge l'ombra del sole. Richiede le mappe di altezza. Solo look moderno; non Basso, Molto basso, Mobile.",
			"Cómo se ve el relieve de cerca. Desplazamiento es el aspecto original; POM oculta el relieve lejano; POM + sombra añade la sombra del sol. Requiere mapas de altura. Solo aspecto moderno; no Bajo, Muy bajo ni móvil.",
			"Как вблизи выглядит рельеф. «Смещение» — прежний вид; POM скрывает дальний рельеф; POM + тень добавляет тень солнца. Нужны карты высот. Только современный вид; не «Низкий», «Очень низкий», мобильный.",
			"Jak z bliska wygląda relief. Przesunięcie to wygląd pierwotny; POM ukrywa dalszy relief; POM + cień dodaje cień słońca. Wymaga map wysokości. Tylko wygląd nowoczesny; nie Niskie, Bardzo niskie, mobilny.",
			"Jak zblízka vypadá reliéf. Posun je původní vzhled; POM skryje vzdálený reliéf; POM + stín přidá sluneční stín. Potřebuje mapy výšky. Jen moderní vzhled; ne Nízké, Velmi nízké, mobilní.",
			"Hogyan néz ki közelről a domborzat. Az eltolás az eredeti megjelenés; a POM elrejti a távoli domborzatot; a POM + árnyék napárnyékot ad. Magasságtérkép kell. Csak modern; nem Alacsony, Nagyon alacsony, mobil.",
			"近くで見た凹凸の見え方。オフセットは従来の見た目、POMは手前の凹凸が奥を隠し、POM＋影は太陽の影も加えます。高さマップが必要。モダン表示のみ（低、最低、モバイルでは無効）。",
			"가까이서 본 요철의 모습. 오프셋은 기존 방식, POM은 가까운 요철이 먼 요철을 가리고, POM + 그림자는 태양 그림자를 더합니다. 높이 맵 필요. 모던 룩 전용(낮음, 매우 낮음, 모바일 제외).",
			"近看凹凸的樣子。位移為原本外觀，POM 讓近處凹凸遮住遠處，POM + 陰影再加入太陽陰影。需要高度圖。僅限現代外觀（低、最低、行動版無效）。")
		.Add("REFII_SET_PARALLAX_QUALITY_OFF", "Off", "Désactivé", "Aus", "Disattivo", "Desactivado", "Выкл.", "Wył.", "Vypnuto",
			"Ki", "オフ", "끔", "關閉")
		.Add("REFII_SET_PARALLAX_QUALITY_OFFSET", "Offset", "Décalage", "Versatz", "Scostamento", "Desplazamiento", "Смещение",
			"Przesunięcie", "Posun", "Eltolás", "オフセット", "오프셋", "位移")
		.Add("REFII_SET_PARALLAX_QUALITY_POM", "POM", "POM", "POM", "POM", "POM", "POM", "POM", "POM", "POM", "POM", "POM", "POM")
		.Add("REFII_SET_PARALLAX_QUALITY_POM_SHADOW", "POM + Shadow", "POM + ombre", "POM + Schatten", "POM + ombra", "POM + sombra",
			"POM + тень", "POM + cień", "POM + stín", "POM + árnyék", "POM＋影", "POM + 그림자", "POM + 陰影");
}
