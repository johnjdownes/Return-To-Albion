namespace Refii.Text;

/// <summary>
/// THE SKIN SCATTERING ROW'S WORDS: the in-game Graphics page's "Skin Scattering" row and its
/// explanation, in every culture <see cref="Cultures"/> states. Shared by every title; added to
/// <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The skin scattering row's words, added to <paramref name="table"/>.</summary>
	private static Table WithSkinWords(Table table) => table
		.Add("REFII_SET_SKIN_SCATTERING", "Skin Scattering", "Diffusion de la lumière dans la peau", "Lichtstreuung in der Haut",
			"Diffusione della luce nella pelle", "Dispersión de luz en la piel", "Рассеяние света в коже",
			"Rozpraszanie światła w skórze", "Rozptyl světla v kůži", "Bőr fényszórása", "肌の光の散乱", "피부 빛 산란", "皮膚光線散射")
		.Add("REFII_SET_SKIN_SCATTERING_DESC",
			"Softer light on the hero's skin, so the face looks less plastic. Modern look only (not Classic, Low or Ultra Low). Applies to characters loaded after the change.",
			"Lumière plus douce sur la peau du héros, pour un visage moins plastique. Look moderne seulement (ni Classique, ni Bas, ni Très bas). S'applique aux personnages chargés ensuite.",
			"Weicheres Licht auf der Haut des Helden, das Gesicht wirkt weniger wie Plastik. Nur moderner Look (nicht Klassisch, Niedrig, Sehr niedrig). Gilt für danach geladene Figuren.",
			"Luce più morbida sulla pelle dell'eroe, il viso sembra meno di plastica. Solo look moderno (non Classico, Basso, Molto basso). Vale per i personaggi caricati dopo.",
			"Luz más suave sobre la piel del héroe; el rostro parece menos de plástico. Solo aspecto moderno (no Clásico, Bajo ni Muy bajo). Se aplica a los personajes cargados después.",
			"Более мягкий свет на коже героя, лицо выглядит менее пластиковым. Только современный вид (не классический, «Низкий», «Очень низкий»). Для персонажей, загруженных после.",
			"Łagodniejsze światło na skórze bohatera, twarz wygląda mniej plastikowo. Tylko wygląd nowoczesny (nie klasyczny, Niskie, Bardzo niskie). Dotyczy postaci wczytanych później.",
			"Měkčí světlo na kůži hrdiny, tvář vypadá méně plasticky. Jen moderní vzhled (ne klasický, Nízké, Velmi nízké). Platí pro postavy načtené později.",
			"Lágyabb fény a hős bőrén, az arc kevésbé tűnik műanyagnak. Csak modern megjelenésnél (nem Klasszikus, Alacsony, Nagyon alacsony). A később betöltött szereplőkre érvényes.",
			"ヒーローの肌の光をやわらかくし、顔がプラスチックっぽく見えにくくなります。モダン表示のみ（クラシック、低、最低では無効）。以後に読み込むキャラクターに適用。",
			"영웅 피부의 빛을 부드럽게 해 얼굴이 덜 플라스틱처럼 보입니다. 모던 룩 전용(클래식, 낮음, 매우 낮음에서는 무효). 이후 불러오는 캐릭터에 적용됩니다.",
			"讓英雄皮膚的光線更柔和，臉看起來不那麼像塑膠。僅限現代外觀（經典、低、最低無效）。套用於之後載入的角色。");
}
