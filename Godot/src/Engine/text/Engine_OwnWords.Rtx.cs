namespace Refii.Text;

/// <summary>
/// THE WORDS FOR WHAT THE PATCHED ENGINE ADDS (<see cref="Refii.Core.Engine_Rtx"/>): the Graphics page's frame
/// generation and ray-traced sun shadow rows, in every culture <see cref="Cultures"/> states.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The two rows' words, added to <paramref name="table"/>.</summary>
	private static Table WithRtxWords(Table table) => table
		.Add("REFII_SET_FRAME_GENERATION", "Frame Generation", "Génération d'images", "Frame-Generierung",
			"Generazione fotogrammi", "Generación de fotogramas", "Генерация кадров", "Generowanie klatek",
			"Generování snímků", "Képkocka-generálás", "フレーム生成", "프레임 생성", "畫格生成")
		.Add("REFII_SET_FRAME_GENERATION_DESC",
			"Adds 1, 2 or 3 extra frames between drawn ones. Motion is smoother, but the controls are not quicker. 2x needs an RTX 40 card; 3x and 4x an RTX 50. Off in menus, videos, split screen and HDR output.",
			"Ajoute 1, 2 ou 3 images entre celles rendues. Mouvement plus fluide, mais commandes pas plus rapides. 2x : carte RTX 40 ; 3x et 4x : RTX 50. Désactivé dans les menus, vidéos, écran partagé et sortie HDR.",
			"Fügt 1, 2 oder 3 Bilder zwischen den gerenderten ein. Flüssigere Bewegung, aber keine schnellere Steuerung. 2x braucht eine RTX 40, 3x und 4x eine RTX 50. Aus in Menüs, Videos, geteiltem Bildschirm und HDR.",
			"Aggiunge 1, 2 o 3 fotogrammi tra quelli disegnati. Movimento più fluido, ma comandi non più rapidi. 2x richiede una RTX 40; 3x e 4x una RTX 50. Disattivata in menu, video, schermo diviso e uscita HDR.",
			"Añade 1, 2 o 3 fotogramas entre los dibujados. Movimiento más fluido, pero controles no más rápidos. 2x necesita una RTX 40; 3x y 4x, una RTX 50. Desactivada en menús, vídeos, pantalla dividida y salida HDR.",
			"Добавляет 1, 2 или 3 кадра между отрисованными. Движение плавнее, но управление не быстрее. Для 2x нужна карта RTX 40, для 3x и 4x — RTX 50. Не работает в меню, видео, на разделённом экране и с выводом HDR.",
			"Dodaje 1, 2 lub 3 klatki między narysowanymi. Ruch jest płynniejszy, ale sterowanie nie jest szybsze. 2x wymaga karty RTX 40, a 3x i 4x RTX 50. Wyłączone w menu, filmach, na podzielonym ekranie i z HDR.",
			"Přidá 1, 2 nebo 3 snímky mezi vykreslené. Pohyb je plynulejší, ale ovládání není rychlejší. 2x potřebuje kartu RTX 40, 3x a 4x RTX 50. Vypnuto v nabídkách, videích, na rozdělené obrazovce a s HDR.",
			"1, 2 vagy 3 képkockát ad a kirajzoltak közé. A mozgás simább, de az irányítás nem gyorsabb. A 2x RTX 40-es, a 3x és 4x RTX 50-es kártyát igényel. Menüben, videóban, osztott képernyőn és HDR-nél kikapcsol.",
			"描画したフレームの間に、グラフィックカードが1、2、3枚のフレームを追加します。動きは滑らかになりますが、操作の反応は速くなりません。2xにはRTX 40、3xと4xにはRTX 50のカードが必要です。メニュー、ムービー、画面分割、HDR出力では働きません。",
			"그래픽 카드가 그려진 프레임 사이에 1, 2 또는 3개의 프레임을 추가합니다. 움직임은 더 부드러워지지만 조작 반응이 빨라지지는 않습니다. 2x는 RTX 40, 3x와 4x는 RTX 50 카드가 필요합니다. 메뉴, 영상, 화면 분할, HDR 출력에서는 꺼집니다.",
			"顯示卡會在繪製的畫格之間加入 1、2 或 3 個額外畫格。動作更流暢，但操作反應不會變快。2x 需要 RTX 40 顯示卡；3x 和 4x 需要 RTX 50 顯示卡。在選單、影片、分割畫面及 HDR 輸出時不會作用。")
		.Add("REFII_SET_RAY_TRACED_SUN_SHADOWS", "Ray-Traced Sun Shadows", "Ombres du soleil en ray tracing",
			"Raytracing-Sonnenschatten", "Ombre del sole in ray tracing", "Sombras del sol con trazado de rayos",
			"Тени от солнца с трассировкой лучей", "Cienie słońca ze śledzeniem promieni",
			"Sluneční stíny se sledováním paprsků", "Sugárkövetett napárnyékok", "レイトレーシングの太陽の影", "레이 트레이싱 태양 그림자",
			"光線追蹤太陽陰影")
		.Add("REFII_SET_RAY_TRACED_SUN_SHADOWS_DESC",
			"Follows rays of light to find the sun's shadows: sharp where things touch the ground, softer further away. Needs a graphics card with ray tracing.",
			"Suit des rayons de lumière pour trouver les ombres du soleil : nettes là où les objets touchent le sol, plus douces plus loin. Demande une carte graphique avec ray tracing.",
			"Verfolgt Lichtstrahlen, um die Schatten der Sonne zu finden: scharf, wo Dinge den Boden berühren, weicher weiter weg. Braucht eine Grafikkarte mit Raytracing.",
			"Segue i raggi di luce per trovare le ombre del sole: nitide dove le cose toccano terra, più morbide più lontano. Richiede una scheda grafica con ray tracing.",
			"Sigue rayos de luz para hallar las sombras del sol: nítidas donde las cosas tocan el suelo, más suaves a lo lejos. Necesita una tarjeta gráfica con trazado de rayos.",
			"Прослеживает лучи света, чтобы найти тени от солнца: чёткие у земли и мягче вдали. Нужна видеокарта с трассировкой лучей.",
			"Śledzi promienie światła, by znaleźć cienie słońca: ostre tam, gdzie rzeczy dotykają ziemi, dalej bardziej miękkie. Wymaga karty graficznej ze śledzeniem promieni.",
			"Sleduje paprsky světla, aby našlo sluneční stíny: ostré tam, kde se věci dotýkají země, dál měkčí. Potřebuje grafickou kartu se sledováním paprsků.",
			"Fénysugarakat követ a nap árnyékaihoz: élesek, ahol a tárgyak a földhöz érnek, távolabb lágyabbak. Sugárkövetésre képes videokártyát igényel.",
			"光の筋をたどって太陽の影を求めます。物が地面に触れる所はくっきりし、離れるほど柔らかくなります。レイトレーシング対応のグラフィックカードが必要です。",
			"빛의 경로를 따라가 태양의 그림자를 구합니다. 물체가 땅에 닿는 곳은 선명하고 멀어질수록 부드러워집니다. 레이 트레이싱을 지원하는 그래픽 카드가 필요합니다.",
			"追蹤光線來求出太陽的陰影：物體接觸地面處清晰，越遠越柔和。需要支援光線追蹤的顯示卡。");
}
