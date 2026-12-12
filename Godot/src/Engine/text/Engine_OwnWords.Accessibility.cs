namespace Refii.Text;

/// <summary>
/// THE CAMERA AND ACCESSIBILITY PAGES' WORDS (9B-2a AAA-32, AAA-33, AAA-17, AAA-11): the in-game Camera and
/// Accessibility pages' titles, row names, explanations and value words, in every culture
/// <see cref="Cultures"/> states. Shared by every title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The Camera and Accessibility pages' words, added to <paramref name="table"/>.</summary>
	private static Table WithAccessibilityWords(Table table) => table
		.Add("REFII_CAMERA", "Camera", "Caméra", "Kamera", "Telecamera", "Cámara", "Камера", "Kamera", "Kamera",
			"Kamera", "カメラ", "카메라", "鏡頭")
		.Add("REFII_ACCESSIBILITY", "Accessibility", "Accessibilité", "Barrierefreiheit", "Accessibilità",
			"Accesibilidad", "Специальные возможности", "Dostępność", "Přístupnost", "Akadálymentesség",
			"アクセシビリティ", "접근성", "協助工具")

		// Camera comfort.
		.Add("REFII_SET_CAMERA_FOV_OFFSET", "Field of View", "Champ de vision", "Sichtfeld", "Campo visivo",
			"Campo de visión", "Поле зрения", "Pole widzenia", "Zorné pole", "Látómező", "視野角", "시야각", "視野")
		.Add("REFII_SET_CAMERA_FOV_OFFSET_DESC",
			"Widens or narrows the view. Scripted scenes keep their own framing.",
			"Élargit ou resserre la vue. Les scènes scénarisées gardent leur propre cadrage.",
			"Erweitert oder verengt die Sicht. Geskriptete Szenen behalten ihren eigenen Bildausschnitt.",
			"Allarga o restringe la visuale. Le scene scriptate mantengono la propria inquadratura.",
			"Amplía o reduce la vista. Las escenas guionizadas mantienen su propio encuadre.",
			"Расширяет или сужает обзор. Постановочные сцены сохраняют свой ракурс.",
			"Poszerza lub zawęża widok. Sceny skryptowe zachowują własne kadrowanie.",
			"Rozšíří nebo zúží pohled. Skriptované scény si ponechají vlastní záběr.",
			"Szélesíti vagy szűkíti a látványt. A forgatókönyv szerinti jelenetek megtartják a saját képkivágásukat.",
			"視界を広げたり狭めたりします。演出シーンは元の構図のままです。",
			"시야를 넓히거나 좁힙니다. 연출 장면은 원래 구도를 유지합니다.",
			"放寬或縮窄視野。腳本場景會保留原本的取景。")
		.Add("REFII_SET_CAMERA_DISTANCE_OFFSET", "Camera Distance", "Distance de la caméra", "Kameraabstand",
			"Distanza della telecamera", "Distancia de la cámara", "Расстояние камеры", "Odległość kamery",
			"Vzdálenost kamery", "Kamera távolsága", "カメラの距離", "카메라 거리", "鏡頭距離")
		.Add("REFII_SET_CAMERA_DISTANCE_OFFSET_DESC",
			"Moves the camera closer to or further from your hero. It does not pull back indoors or while aiming.",
			"Rapproche ou éloigne la caméra de votre héros. Elle ne recule pas en intérieur ni pendant la visée.",
			"Bewegt die Kamera näher an deinen Helden heran oder weiter weg. In Innenräumen und beim Zielen zieht sie sich nicht zurück.",
			"Avvicina o allontana la telecamera dal tuo eroe. Non si allontana al chiuso né durante la mira.",
			"Acerca o aleja la cámara de tu héroe. No se aleja en interiores ni al apuntar.",
			"Приближает или отдаляет камеру от героя. В помещениях и при прицеливании камера не отъезжает.",
			"Przybliża lub oddala kamerę od bohatera. Nie oddala się we wnętrzach ani podczas celowania.",
			"Přiblíží nebo oddálí kameru od hrdiny. V interiérech a při míření se neoddaluje.",
			"Közelebb vagy távolabb viszi a kamerát a hősödtől. Beltérben és célzás közben nem húzódik hátrébb.",
			"カメラをヒーローに近づけたり遠ざけたりします。屋内や狙いを付けている間は後ろに下がりません。",
			"카메라를 영웅에게 더 가깝게 또는 멀리 둡니다. 실내나 조준 중에는 뒤로 물러나지 않습니다.",
			"讓鏡頭靠近或遠離你的英雄。在室內或瞄準時不會向後拉遠。")
		.Add("REFII_SET_CAMERA_SHAKE_SCALE", "Camera Shake", "Tremblement de la caméra", "Kamerawackeln",
			"Tremolio della telecamera", "Vibración de la cámara", "Тряска камеры", "Drgania kamery",
			"Otřesy kamery", "Kamerarázkódás", "カメラの揺れ", "카메라 흔들림", "鏡頭晃動")
		.Add("REFII_SET_CAMERA_SHAKE_SCALE_DESC",
			"How much the camera shakes from blows, spells and explosions. 0% keeps it still.",
			"L'intensité du tremblement de la caméra lors des coups, sorts et explosions. 0 % la garde immobile.",
			"Wie stark die Kamera bei Treffern, Zaubern und Explosionen wackelt. 0 % hält sie ruhig.",
			"Quanto trema la telecamera per colpi, incantesimi ed esplosioni. 0% la tiene ferma.",
			"Cuánto vibra la cámara con golpes, hechizos y explosiones. 0 % la mantiene quieta.",
			"Насколько сильно трясётся камера от ударов, заклинаний и взрывов. 0% — без тряски.",
			"Jak mocno kamera drga od ciosów, zaklęć i wybuchów. 0% utrzymuje ją nieruchomo.",
			"Jak moc se kamera otřásá při úderech, kouzlech a výbuších. 0 % ji drží v klidu.",
			"Mennyire rázkódik a kamera ütésektől, varázslatoktól és robbanásoktól. 0% esetén mozdulatlan marad.",
			"攻撃、魔法、爆発でカメラがどれだけ揺れるかです。0%で揺れなくなります。",
			"타격, 주문, 폭발로 카메라가 흔들리는 정도입니다. 0%이면 흔들리지 않습니다.",
			"鏡頭因攻擊、法術與爆炸而晃動的程度。0% 時保持靜止。")

		// The HUD.
		.Add("REFII_SET_HUD_SCALE", "HUD Size", "Taille de l'interface", "HUD-Größe", "Dimensione HUD",
			"Tamaño de la interfaz", "Размер интерфейса", "Rozmiar interfejsu", "Velikost rozhraní",
			"Kezelőfelület mérete", "HUDのサイズ", "HUD 크기", "HUD 大小")
		.Add("REFII_SET_HUD_SCALE_DESC",
			"Makes the on-screen health, prompts and other HUD pieces larger or smaller.",
			"Agrandit ou réduit la santé, les invites et les autres éléments affichés à l'écran.",
			"Macht Gesundheit, Hinweise und andere Bildschirmanzeigen größer oder kleiner.",
			"Ingrandisce o rimpicciolisce salute, suggerimenti e gli altri elementi a schermo.",
			"Agranda o reduce la salud, los avisos y los demás elementos en pantalla.",
			"Увеличивает или уменьшает здоровье, подсказки и другие элементы на экране.",
			"Powiększa lub zmniejsza zdrowie, podpowiedzi i inne elementy na ekranie.",
			"Zvětší nebo zmenší zdraví, výzvy a další prvky na obrazovce.",
			"Nagyobbra vagy kisebbre állítja az életerőt, a jelzéseket és a képernyő többi elemét.",
			"体力表示やボタン表示などの画面上の要素を大きくしたり小さくしたりします。",
			"체력, 안내 표시 등 화면 요소를 크게 또는 작게 만듭니다.",
			"放大或縮小畫面上的生命值、提示與其他介面元素。")
		// The menu text.
		.Add("REFII_SET_MENU_TEXT_SCALE", "Menu Text Size", "Taille du texte des menus", "Menütextgröße",
			"Dimensione testo dei menu", "Tamaño del texto de los menús", "Размер текста меню",
			"Rozmiar tekstu menu", "Velikost textu nabídek", "Menüszöveg mérete", "メニュー文字サイズ",
			"메뉴 글자 크기", "選單文字大小")
		.Add("REFII_SET_MENU_TEXT_SCALE_DESC",
			"Makes the text in the pause book, options, inventory, map and other menus larger or smaller. Lower it if text runs out of its box.",
			"Agrandit ou réduit le texte du livre de pause, des options, de l'inventaire, de la carte et des autres menus. Réduisez-le si le texte déborde de son cadre.",
			"Macht den Text im Pausenbuch, in den Optionen, im Inventar, auf der Karte und in anderen Menüs größer oder kleiner. Verkleinern Sie ihn, wenn Text aus seinem Feld läuft.",
			"Ingrandisce o rimpicciolisce il testo del libro di pausa, delle opzioni, dell'inventario, della mappa e degli altri menu. Riducilo se il testo esce dal suo riquadro.",
			"Agranda o reduce el texto del libro de pausa, las opciones, el inventario, el mapa y otros menús. Redúcelo si el texto se sale de su recuadro.",
			"Увеличивает или уменьшает текст в книге паузы, настройках, инвентаре, карте и других меню. Уменьшите его, если текст не помещается в рамку.",
			"Powiększa lub zmniejsza tekst w księdze pauzy, opcjach, ekwipunku, mapie i innych menu. Zmniejsz go, jeśli tekst wychodzi poza ramkę.",
			"Zvětší nebo zmenší text v knize pauzy, nastavení, inventáři, mapě a dalších nabídkách. Zmenšete ho, pokud text přesahuje své pole.",
			"Nagyobbra vagy kisebbre állítja a szünetkönyv, a beállítások, a készlet, a térkép és a többi menü szövegét. Csökkentse, ha a szöveg kilóg a keretéből.",
			"ポーズブック、オプション、所持品、マップなどのメニューの文字を大きくしたり小さくしたりします。文字が枠からはみ出す場合は小さくしてください。",
			"일시정지 책, 옵션, 인벤토리, 지도 등 메뉴의 글자를 크게 또는 작게 만듭니다. 글자가 상자를 벗어나면 줄이세요.",
			"放大或縮小暫停書、選項、物品欄、地圖等選單中的文字。若文字超出方框，請調小。")
		.Add("REFII_SET_HUD_SAFE_ZONE", "HUD Safe Zone", "Zone sûre de l'interface", "HUD-Sicherheitsbereich",
			"Area sicura HUD", "Zona segura de la interfaz", "Безопасная зона интерфейса",
			"Bezpieczny obszar interfejsu", "Bezpečná zóna rozhraní", "Kezelőfelület biztonsági zónája",
			"HUDのセーフゾーン", "HUD 안전 영역", "HUD 安全區域")
		.Add("REFII_SET_HUD_SAFE_ZONE_DESC",
			"Pulls the HUD in from the screen edges. Lower it if your TV cuts off the corners.",
			"Rapproche l'interface du centre de l'écran. Réduisez-la si votre téléviseur coupe les coins.",
			"Rückt den HUD von den Bildschirmrändern ab. Verringere den Wert, wenn dein Fernseher die Ecken abschneidet.",
			"Allontana l'HUD dai bordi dello schermo. Riducila se il televisore taglia gli angoli.",
			"Aleja la interfaz de los bordes de la pantalla. Redúcela si tu televisor recorta las esquinas.",
			"Отодвигает интерфейс от краёв экрана. Уменьшите значение, если телевизор обрезает углы.",
			"Odsuwa interfejs od krawędzi ekranu. Zmniejsz wartość, jeśli telewizor obcina rogi.",
			"Odsune rozhraní od okrajů obrazovky. Snižte hodnotu, pokud televizor ořezává rohy.",
			"Beljebb húzza a kezelőfelületet a képernyő szélétől. Csökkentsd, ha a tévé levágja a sarkokat.",
			"HUDを画面の端から内側に寄せます。テレビで隅が切れる場合は下げてください。",
			"HUD를 화면 가장자리에서 안쪽으로 옮깁니다. TV에서 모서리가 잘리면 낮추세요.",
			"將介面從畫面邊緣往內移。若電視裁切了四角，請調低此值。")

		// Vision.
		.Add("REFII_SET_COLORBLIND_MODE", "Colour-Blind Mode", "Mode daltonien", "Farbenblind-Modus",
			"Modalità daltonismo", "Modo para daltónicos", "Режим для дальтоников", "Tryb dla daltonistów",
			"Režim pro barvoslepé", "Színtévesztő mód", "色覚補正モード", "색맹 모드", "色盲模式")
		.Add("REFII_SET_COLORBLIND_MODE_DESC",
			"Shifts colours so the ones you find hard to tell apart stand out from each other. Affects the whole screen.",
			"Décale les couleurs pour que celles que vous distinguez mal se démarquent. S'applique à tout l'écran.",
			"Verschiebt Farben, damit schwer unterscheidbare Farben sich voneinander abheben. Wirkt auf den ganzen Bildschirm.",
			"Sposta i colori in modo che quelli difficili da distinguere risaltino tra loro. Agisce su tutto lo schermo.",
			"Cambia los colores para que los que te cuesta distinguir se diferencien. Afecta a toda la pantalla.",
			"Смещает цвета, чтобы трудноразличимые оттенки отличались друг от друга. Действует на весь экран.",
			"Przesuwa kolory, aby te trudne do odróżnienia wyraźnie się różniły. Działa na cały ekran.",
			"Posune barvy tak, aby se ty, které těžko rozlišujete, od sebe odlišily. Platí pro celou obrazovku.",
			"Eltolja a színeket, hogy a nehezen megkülönböztethetők elváljanak egymástól. Az egész képernyőre hat.",
			"見分けにくい色どうしが区別しやすくなるよう色を調整します。画面全体に適用されます。",
			"구별하기 어려운 색이 서로 잘 구분되도록 색을 조정합니다. 화면 전체에 적용됩니다.",
			"調整色彩，讓難以分辨的顏色彼此區隔。套用於整個畫面。")
		.Add("REFII_SET_COLORBLIND_MODE_PROTANOPIA", "Protanopia (red)", "Protanopie (rouge)", "Protanopie (Rot)",
			"Protanopia (rosso)", "Protanopía (rojo)", "Протанопия (красный)", "Protanopia (czerwony)",
			"Protanopie (červená)", "Protanópia (vörös)", "1型色覚（赤）", "적색맹", "紅色盲")
		.Add("REFII_SET_COLORBLIND_MODE_DEUTERANOPIA", "Deuteranopia (green)", "Deutéranopie (vert)",
			"Deuteranopie (Grün)", "Deuteranopia (verde)", "Deuteranopía (verde)", "Дейтеранопия (зелёный)",
			"Deuteranopia (zielony)", "Deuteranopie (zelená)", "Deuteranópia (zöld)", "2型色覚（緑）", "녹색맹", "綠色盲")
		.Add("REFII_SET_COLORBLIND_MODE_TRITANOPIA", "Tritanopia (blue)", "Tritanopie (bleu)", "Tritanopie (Blau)",
			"Tritanopia (blu)", "Tritanopía (azul)", "Тританопия (синий)", "Tritanopia (niebieski)",
			"Tritanopie (modrá)", "Tritanópia (kék)", "3型色覚（青）", "청색맹", "藍色盲")
		.Add("REFII_SET_COLORBLIND_STRENGTH", "Colour-Blind Strength", "Intensité du mode daltonien",
			"Stärke des Farbenblind-Modus", "Intensità daltonismo", "Intensidad del modo para daltónicos",
			"Сила коррекции цвета", "Siła trybu dla daltonistów", "Síla režimu pro barvoslepé",
			"Színtévesztő mód erőssége", "色覚補正の強さ", "색맹 보정 강도", "色盲模式強度")
		.Add("REFII_SET_COLORBLIND_STRENGTH_DESC", "How strongly colours are shifted.",
			"L'intensité du décalage des couleurs.", "Wie stark die Farben verschoben werden.",
			"Quanto vengono spostati i colori.", "Cuánto se cambian los colores.", "Насколько сильно смещаются цвета.",
			"Jak mocno przesuwane są kolory.", "Jak silně se barvy posouvají.", "Mennyire tolódnak el a színek.",
			"色をどれだけ強く調整するかです。", "색을 얼마나 강하게 조정할지 정합니다.", "色彩調整的強度。")
		.Add("REFII_SET_REDUCE_SCREEN_FLASHES", "Reduce Screen Flashes", "Réduire les flashs à l'écran",
			"Bildschirmblitze verringern", "Riduci i lampi sullo schermo", "Reducir destellos en pantalla",
			"Уменьшить вспышки на экране", "Ogranicz błyski ekranu", "Omezit záblesky obrazovky",
			"Képernyővillanások csökkentése", "画面のフラッシュを減らす", "화면 번쩍임 줄이기", "減少畫面閃光")
		.Add("REFII_SET_REDUCE_SCREEN_FLASHES_DESC",
			"Dims lightning flashes and turns off the wavy screen when your hero is drunk.",
			"Atténue les éclairs et supprime l'ondulation de l'écran quand votre héros est ivre.",
			"Dämpft Blitze und schaltet das wabernde Bild ab, wenn dein Held betrunken ist.",
			"Attenua i lampi e disattiva l'ondeggiamento dello schermo quando il tuo eroe è ubriaco.",
			"Atenúa los relámpagos y desactiva la ondulación de la pantalla cuando tu héroe está ebrio.",
			"Приглушает вспышки молний и отключает колыхание экрана, когда герой пьян.",
			"Przygasza błyskawice i wyłącza falowanie obrazu, gdy bohater jest pijany.",
			"Ztlumí blesky a vypne vlnění obrazu, když je hrdina opilý.",
			"Tompítja a villámokat, és kikapcsolja a hullámzó képet, amikor a hősöd részeg.",
			"稲妻の光を抑え、ヒーローが酔ったときの画面の揺らぎをなくします。",
			"번개 섬광을 줄이고 영웅이 취했을 때 화면이 일렁이는 효과를 끕니다.",
			"減弱閃電的光，並在英雄酒醉時關閉畫面晃動效果。")

		// Subtitles.
		.Add("REFII_SET_SUBTITLE_SIZE", "Subtitle Size", "Taille des sous-titres", "Untertitelgröße",
			"Dimensione dei sottotitoli", "Tamaño de los subtítulos", "Размер субтитров", "Rozmiar napisów",
			"Velikost titulků", "Feliratok mérete", "字幕のサイズ", "자막 크기", "字幕大小")
		.Add("REFII_SET_SUBTITLE_SIZE_DESC", "How large spoken lines are written on screen.",
			"La taille des répliques écrites à l'écran.", "Wie groß gesprochene Zeilen auf dem Bildschirm stehen.",
			"Quanto sono grandi le battute scritte sullo schermo.",
			"El tamaño de las frases habladas escritas en pantalla.",
			"Размер реплик, выводимых на экран.", "Wielkość wypowiadanych kwestii na ekranie.",
			"Jak velké jsou mluvené repliky na obrazovce.", "Mekkorák a kimondott mondatok a képernyőn.",
			"画面に表示されるせりふの大きさです。", "화면에 표시되는 대사의 크기입니다.", "畫面上顯示的對白文字大小。")
		.Add("REFII_SET_SUBTITLE_SIZE_SMALL", "Small", "Petite", "Klein", "Piccola", "Pequeño", "Мелкий", "Mały",
			"Malé", "Kicsi", "小", "작게", "小")
		.Add("REFII_SET_SUBTITLE_SIZE_DEFAULT", "Default", "Par défaut", "Standard", "Predefinita", "Predeterminado",
			"Обычный", "Domyślny", "Výchozí", "Alapértelmezett", "標準", "기본", "預設")
		.Add("REFII_SET_SUBTITLE_SIZE_LARGE", "Large", "Grande", "Groß", "Grande", "Grande", "Крупный", "Duży",
			"Velké", "Nagy", "大", "크게", "大")
		.Add("REFII_SET_SUBTITLE_SIZE_LARGER", "Larger", "Très grande", "Größer", "Più grande", "Más grande",
			"Очень крупный", "Większy", "Větší", "Nagyobb", "特大", "더 크게", "特大")
		.Add("REFII_SET_SUBTITLE_BACKDROP", "Subtitle Background", "Fond des sous-titres", "Untertitelhintergrund",
			"Sfondo dei sottotitoli", "Fondo de los subtítulos", "Фон субтитров", "Tło napisów", "Pozadí titulků",
			"Feliratok háttere", "字幕の背景", "자막 배경", "字幕背景")
		.Add("REFII_SET_SUBTITLE_BACKDROP_DESC",
			"The dark panel behind subtitles. A solid panel is easiest to read over bright scenes.",
			"Le panneau sombre derrière les sous-titres. Un panneau opaque se lit mieux sur les scènes claires.",
			"Die dunkle Fläche hinter den Untertiteln. Eine deckende Fläche ist vor hellen Szenen am besten lesbar.",
			"Il pannello scuro dietro i sottotitoli. Un pannello pieno è più leggibile sulle scene luminose.",
			"El panel oscuro detrás de los subtítulos. Un panel opaco se lee mejor sobre escenas claras.",
			"Тёмная подложка за субтитрами. Сплошную легче всего читать на светлом фоне.",
			"Ciemny panel za napisami. Pełny panel najłatwiej czytać na jasnym tle.",
			"Tmavý panel za titulky. Plný panel se na světlých scénách čte nejlépe.",
			"A feliratok mögötti sötét sáv. A tömör sáv világos jeleneteknél a legjobban olvasható.",
			"字幕の後ろの暗いパネルです。明るい場面では不透明が最も読みやすくなります。",
			"자막 뒤의 어두운 패널입니다. 밝은 장면에서는 불투명이 가장 읽기 쉽습니다.",
			"字幕後方的深色面板。在明亮場景中，不透明面板最容易閱讀。")
		.Add("REFII_SET_SUBTITLE_BACKDROP_LIGHT", "See-through", "Transparent", "Durchscheinend", "Trasparente",
			"Translúcido", "Прозрачный", "Przezroczyste", "Průhledné", "Áttetsző", "半透明", "반투명", "半透明")
		.Add("REFII_SET_SUBTITLE_BACKDROP_SOLID", "Solid", "Opaque", "Deckend", "Pieno", "Opaco", "Сплошной",
			"Pełne", "Plné", "Tömör", "不透明", "불투명", "不透明")

		// Hold to toggle.
		.Add("REFII_SET_HOLD_TO_TOGGLE_SPRINT", "Toggle Sprint", "Sprint en bascule", "Sprinten umschalten",
			"Scatto a commutazione", "Esprintar con un toque", "Переключение бега", "Przełączanie sprintu",
			"Přepínání sprintu", "Futás kapcsolóval", "ダッシュの切り替え", "달리기 전환", "切換衝刺")
		.Add("REFII_SET_HOLD_TO_TOGGLE_SPRINT_DESC",
			"Press the sprint key once to start running and again to stop, instead of holding it. Keyboard only.",
			"Appuyez une fois sur la touche de sprint pour courir et encore pour arrêter, au lieu de la maintenir. Clavier uniquement.",
			"Drücke die Sprinttaste einmal zum Losrennen und erneut zum Anhalten, statt sie zu halten. Nur Tastatur.",
			"Premi una volta il tasto di scatto per correre e di nuovo per fermarti, invece di tenerlo premuto. Solo tastiera.",
			"Pulsa una vez la tecla de esprintar para correr y otra para parar, en lugar de mantenerla. Solo teclado.",
			"Нажмите клавишу бега один раз, чтобы побежать, и ещё раз, чтобы остановиться, вместо удержания. Только клавиатура.",
			"Naciśnij klawisz sprintu raz, aby biec, i ponownie, aby przestać, zamiast go przytrzymywać. Tylko klawiatura.",
			"Stiskněte klávesu sprintu jednou pro běh a znovu pro zastavení, místo držení. Pouze klávesnice.",
			"Nyomd meg egyszer a futás gombját az induláshoz, majd újra a megálláshoz, ahelyett hogy nyomva tartanád. Csak billentyűzet.",
			"ダッシュキーを押し続ける代わりに、1回押すと走り出し、もう1回押すと止まります。キーボードのみ。",
			"달리기 키를 누르고 있는 대신 한 번 눌러 달리고 다시 눌러 멈춥니다. 키보드 전용입니다.",
			"按一下衝刺鍵開始奔跑，再按一下停止，不必按住。僅限鍵盤。")
		.Add("REFII_SET_HOLD_TO_TOGGLE_LOCK_ON", "Toggle Target Lock", "Verrouillage en bascule",
			"Zielerfassung umschalten", "Aggancio a commutazione", "Fijar objetivo con un toque",
			"Переключение захвата цели", "Przełączanie namierzania", "Přepínání zaměření cíle",
			"Célrögzítés kapcsolóval", "ロックオンの切り替え", "목표 고정 전환", "切換目標鎖定")
		.Add("REFII_SET_HOLD_TO_TOGGLE_LOCK_ON_DESC",
			"Press target lock once to lock on and again to let go, instead of holding it.",
			"Appuyez une fois pour verrouiller une cible et encore pour la relâcher, au lieu de maintenir.",
			"Drücke die Zielerfassung einmal zum Anvisieren und erneut zum Lösen, statt sie zu halten.",
			"Premi una volta per agganciare un bersaglio e di nuovo per sganciarlo, invece di tenere premuto.",
			"Pulsa una vez para fijar un objetivo y otra para soltarlo, en lugar de mantener pulsado.",
			"Нажмите один раз, чтобы захватить цель, и ещё раз, чтобы отпустить, вместо удержания.",
			"Naciśnij raz, aby namierzyć cel, i ponownie, aby go puścić, zamiast przytrzymywać.",
			"Stiskněte jednou pro zaměření cíle a znovu pro uvolnění, místo držení.",
			"Nyomd meg egyszer a célrögzítéshez, majd újra az elengedéshez, ahelyett hogy nyomva tartanád.",
			"押し続ける代わりに、1回押すとロックオンし、もう1回押すと解除します。",
			"누르고 있는 대신 한 번 눌러 목표를 고정하고 다시 눌러 해제합니다.",
			"按一下鎖定目標，再按一下解除，不必按住。")
		.Add("REFII_SET_HOLD_TO_TOGGLE_AIM", "Toggle Aim View", "Visée en bascule", "Zielansicht umschalten",
			"Mira a commutazione", "Vista de apuntado con un toque", "Переключение прицеливания",
			"Przełączanie widoku celowania", "Přepínání pohledu míření", "Célzó nézet kapcsolóval",
			"エイム視点の切り替え", "조준 시점 전환", "切換瞄準視角")
		.Add("REFII_SET_HOLD_TO_TOGGLE_AIM_DESC",
			"Press the aim view button once to look down your sights and again to come out, instead of holding it.",
			"Appuyez une fois pour passer en vue de visée et encore pour en sortir, au lieu de maintenir.",
			"Drücke die Zielansicht einmal zum Zielen und erneut zum Verlassen, statt sie zu halten.",
			"Premi una volta per entrare nella visuale di mira e di nuovo per uscirne, invece di tenere premuto.",
			"Pulsa una vez para entrar en la vista de apuntado y otra para salir, en lugar de mantener pulsado.",
			"Нажмите один раз, чтобы прицелиться, и ещё раз, чтобы выйти из прицеливания, вместо удержания.",
			"Naciśnij raz, aby przejść do widoku celowania, i ponownie, aby z niego wyjść, zamiast przytrzymywać.",
			"Stiskněte jednou pro přechod do pohledu míření a znovu pro jeho opuštění, místo držení.",
			"Nyomd meg egyszer a célzó nézethez, majd újra a kilépéshez, ahelyett hogy nyomva tartanád.",
			"押し続ける代わりに、1回押すとエイム視点になり、もう1回押すと戻ります。",
			"누르고 있는 대신 한 번 눌러 조준 시점으로 들어가고 다시 눌러 나옵니다.",
			"按一下進入瞄準視角，再按一下離開，不必按住。")
		.Add("REFII_SET_HOLD_TO_TOGGLE_WHEELS", "Toggle Wheels", "Roues en bascule", "Auswahlräder umschalten",
			"Ruote a commutazione", "Ruedas con un toque", "Переключение колёс выбора", "Przełączanie kół wyboru",
			"Přepínání kol výběru", "Választókerekek kapcsolóval", "ホイールの切り替え", "휠 전환", "切換輪盤")
		.Add("REFII_SET_HOLD_TO_TOGGLE_WHEELS_DESC",
			"Press once to open the expression or spell wheel and again to close it, instead of holding it.",
			"Appuyez une fois pour ouvrir la roue des expressions ou des sorts et encore pour la fermer, au lieu de maintenir.",
			"Drücke einmal, um das Ausdrucks- oder Zauberrad zu öffnen, und erneut, um es zu schließen, statt es zu halten.",
			"Premi una volta per aprire la ruota delle espressioni o degli incantesimi e di nuovo per chiuderla, invece di tenere premuto.",
			"Pulsa una vez para abrir la rueda de expresiones o de hechizos y otra para cerrarla, en lugar de mantener pulsado.",
			"Нажмите один раз, чтобы открыть колесо выражений или заклинаний, и ещё раз, чтобы закрыть, вместо удержания.",
			"Naciśnij raz, aby otworzyć koło ekspresji lub zaklęć, i ponownie, aby je zamknąć, zamiast przytrzymywać.",
			"Stiskněte jednou pro otevření kola výrazů nebo kouzel a znovu pro jeho zavření, místo držení.",
			"Nyomd meg egyszer a kifejezés- vagy varázslatkerék megnyitásához, majd újra a bezárásához, ahelyett hogy nyomva tartanád.",
			"押し続ける代わりに、1回押すと表現または魔法のホイールが開き、もう1回押すと閉じます。",
			"누르고 있는 대신 한 번 눌러 표현 또는 주문 휠을 열고 다시 눌러 닫습니다.",
			"按一下開啟表情或法術輪盤，再按一下關閉，不必按住。");
}
