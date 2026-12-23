namespace Refii.Text;

/// <summary>
/// THE SETTINGS PAGES' WORDS (9B-1a AAA-25): the in-game Display and Graphics pages' row names,
/// their explanations, their value words and the "Keep these settings?" prompt, in every culture
/// <see cref="Cultures"/> states. Shared by every title; added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The settings pages' words, added to <paramref name="table"/>.</summary>
	private static Table WithSettingsWords(Table table) => table
		.Add("REFII_GRAPHICS", "Graphics", "Graphismes", "Grafik", "Grafica", "Gráficos", "Графика", "Grafika",
			"Grafika", "Grafika", "グラフィック", "그래픽", "圖形")
		.Add("REFII_SETTINGS", "Settings", "Paramètres", "Einstellungen", "Impostazioni", "Ajustes", "Настройки",
			"Ustawienia", "Nastavení", "Beállítások", "設定", "설정", "設定")
		.Add("REFII_SET_NOTE_NEXT_LEVEL", "Takes effect at the next loading screen.",
			"Prend effet au prochain écran de chargement.", "Wirkt ab dem nächsten Ladebildschirm.",
			"Ha effetto dalla prossima schermata di caricamento.", "Se aplica en la próxima pantalla de carga.",
			"Вступит в силу на следующем экране загрузки.", "Zadziała od następnego ekranu wczytywania.",
			"Projeví se při příští načítací obrazovce.", "A következő töltőképernyőnél lép életbe.",
			"次のロード画面から反映されます。", "다음 로딩 화면부터 적용됩니다.", "將於下一個載入畫面生效。")
		.Add("REFII_SET_NOTE_RESTART", "Part of this takes effect the next time you start the game.",
			"Une partie s'applique au prochain lancement du jeu.",
			"Ein Teil davon wirkt erst beim nächsten Spielstart.", "Una parte ha effetto al prossimo avvio del gioco.",
			"Una parte se aplica la próxima vez que se inicie el juego.",
			"Часть изменений вступит в силу при следующем запуске игры.",
			"Część zmian zadziała po ponownym uruchomieniu gry.", "Část se projeví při příštím spuštění hry.",
			"Egy része a játék következő indításakor lép életbe.", "一部はゲームの次回起動時に反映されます。", "일부는 다음에 게임을 시작할 때 적용됩니다.",
			"部分設定將於下次啟動遊戲時生效。")
		.Add("REFII_SET_KEEP_BODY", "Keep these settings? Reverting in {0} s.",
			"Conserver ces paramètres ? Retour aux précédents dans {0} s.",
			"Diese Einstellungen behalten? Zurücksetzen in {0} s.",
			"Mantenere queste impostazioni? Ripristino tra {0} s.", "¿Mantener estos ajustes? Se revertirán en {0} s.",
			"Сохранить эти настройки? Возврат через {0} с.", "Zachować te ustawienia? Przywrócenie za {0} s.",
			"Ponechat tato nastavení? Návrat za {0} s.",
			"Megtartod ezeket a beállításokat? Visszaállítás {0} mp múlva.", "この設定を保持しますか？ {0}秒後に元に戻ります。",
			"이 설정을 유지하시겠습니까? {0}초 후 되돌립니다.", "要保留這些設定嗎？將於 {0} 秒後還原。")
		.Add("REFII_SET_KEEP", "Keep", "Conserver", "Behalten", "Mantieni", "Mantener", "Сохранить", "Zachowaj",
			"Ponechat", "Megtartás", "保持", "유지", "保留")
		.Add("REFII_SET_REVERT", "Revert", "Rétablir", "Zurücksetzen", "Ripristina", "Revertir", "Вернуть", "Przywróć",
			"Vrátit", "Visszaállítás", "元に戻す", "되돌리기", "還原")
		.Add("REFII_SET_VALUE_OFF", "Off", "Désactivé", "Aus", "Disattivo", "Desactivado", "Выкл.", "Wył.", "Vypnuto",
			"Ki", "オフ", "끄기", "關閉")
		.Add("REFII_SET_VALUE_ON", "On", "Activé", "An", "Attivo", "Activado", "Вкл.", "Wł.", "Zapnuto", "Be", "オン",
			"켜기", "開啟")
		.Add("REFII_SET_VALUE_AUTO", "Auto", "Auto", "Auto", "Auto", "Automático", "Авто", "Auto", "Automaticky",
			"Automatikus", "自動", "자동", "自動")
		.Add("REFII_SET_VALUE_LOW", "Low", "Faible", "Niedrig", "Bassa", "Baja", "Низкое", "Niskie", "Nízká",
			"Alacsony", "低", "낮음", "低")
		.Add("REFII_SET_VALUE_MEDIUM", "Medium", "Moyenne", "Mittel", "Media", "Media", "Среднее", "Średnie",
			"Střední", "Közepes", "中", "중간", "中")
		.Add("REFII_SET_VALUE_HIGH", "High", "Élevée", "Hoch", "Alta", "Alta", "Высокое", "Wysokie", "Vysoká", "Magas",
			"高", "높음", "高")
		.Add("REFII_SET_VALUE_FULL", "Full", "Complète", "Voll", "Completa", "Completa", "Полное", "Pełne", "Plná",
			"Teljes", "最大", "최대", "完整")
		.Add("REFII_SET_VALUE_ULTRA", "Ultra", "Ultra", "Ultra", "Ultra", "Ultra", "Ультра", "Ultra", "Ultra", "Ultra",
			"ウルトラ", "울트라", "極致")
		.Add("REFII_SET_VALUE_BALANCED", "Balanced", "Équilibrée", "Ausgewogen", "Bilanciata", "Equilibrada",
			"Сбалансированное", "Zrównoważone", "Vyvážená", "Kiegyensúlyozott", "バランス", "균형", "平衡")
		.Add("REFII_SET_VALUE_CUSTOM", "Custom", "Personnalisé", "Benutzerdefiniert", "Personalizzata",
			"Personalizado", "Своё", "Własne", "Vlastní", "Egyéni", "カスタム", "사용자 지정", "自訂")
		.Add("REFII_SET_VALUE_ULTRA_LOW", "Ultra Low", "Très faible", "Sehr niedrig", "Molto bassa", "Muy baja",
			"Очень низкое", "Bardzo niskie", "Velmi nízká", "Nagyon alacsony", "最低", "매우 낮음", "極低")
		.Add("REFII_SET_VALUE_BILINEAR", "Bilinear", "Bilinéaire", "Bilinear", "Bilineare", "Bilineal", "Билинейное",
			"Dwuliniowe", "Bilineární", "Bilineáris", "バイリニア", "쌍선형", "雙線性")
		.Add("REFII_SET_VALUE_NEAREST", "Nearest", "Plus proche voisin", "Nächster Nachbar", "Vicino più prossimo",
			"Vecino más cercano", "Ближайший сосед", "Najbliższy sąsiad", "Nejbližší soused", "Legközelebbi szomszéd",
			"ニアレスト", "최근접", "最近鄰")
		.Add("REFII_SET_FSR_QUALITY_CUSTOM", "Custom (render scale)", "Personnalisé (échelle de rendu)",
			"Benutzerdefiniert (Renderskalierung)", "Personalizzata (scala di rendering)",
			"Personalizado (escala de renderizado)", "Своё (масштаб рендеринга)", "Własne (skala renderowania)",
			"Vlastní (měřítko vykreslování)", "Egyéni (renderelési méret)", "カスタム（描画スケール）", "사용자 지정(렌더링 배율)",
			"自訂（算繪比例）")
		.Add("REFII_SET_FSR_QUALITY_NATIVE", "Native (100%)", "Native (100 %)", "Nativ (100 %)", "Nativa (100%)",
			"Nativa (100 %)", "Родное (100%)", "Natywna (100%)", "Nativní (100 %)", "Natív (100%)", "ネイティブ（100%）",
			"기본(100%)", "原生（100%）")
		.Add("REFII_SET_FSR_QUALITY_ULTRA_QUALITY", "Ultra Quality (77%)", "Ultra qualité (77 %)",
			"Ultra-Qualität (77 %)", "Qualità ultra (77%)", "Calidad ultra (77 %)", "Ультракачество (77%)",
			"Ultra jakość (77%)", "Ultra kvalita (77 %)", "Ultra minőség (77%)", "ウルトラクオリティ（77%）", "울트라 품질(77%)",
			"極致品質（77%）")
		.Add("REFII_SET_FSR_QUALITY_QUALITY", "Quality (67%)", "Qualité (67 %)", "Qualität (67 %)", "Qualità (67%)",
			"Calidad (67 %)", "Качество (67%)", "Jakość (67%)", "Kvalita (67 %)", "Minőség (67%)", "クオリティ（67%）",
			"품질(67%)", "品質（67%）")
		.Add("REFII_SET_FSR_QUALITY_BALANCED", "Balanced (59%)", "Équilibré (59 %)", "Ausgewogen (59 %)",
			"Bilanciata (59%)", "Equilibrado (59 %)", "Баланс (59%)", "Zrównoważona (59%)", "Vyvážená (59 %)",
			"Kiegyensúlyozott (59%)", "バランス（59%）", "균형(59%)", "平衡（59%）")
		.Add("REFII_SET_FSR_QUALITY_PERFORMANCE", "Performance (50%)", "Performance (50 %)", "Leistung (50 %)",
			"Prestazioni (50%)", "Rendimiento (50 %)", "Производительность (50%)", "Wydajność (50%)", "Výkon (50 %)",
			"Teljesítmény (50%)", "パフォーマンス（50%）", "성능(50%)", "效能（50%）")
		.Add("REFII_SET_FSR_QUALITY_ULTRA_PERFORMANCE", "Ultra Performance (33%)", "Ultra performance (33 %)",
			"Ultra-Leistung (33 %)", "Prestazioni ultra (33%)", "Rendimiento ultra (33 %)",
			"Ультрапроизводительность (33%)", "Ultra wydajność (33%)", "Ultra výkon (33 %)",
			"Ultra teljesítmény (33%)", "ウルトラパフォーマンス（33%）", "울트라 성능(33%)", "極致效能（33%）")
		.Add("REFII_SET_MONITOR", "Monitor", "Écran", "Monitor", "Monitor", "Monitor", "Монитор", "Monitor", "Monitor",
			"Monitor", "モニター", "모니터", "顯示器")
		.Add("REFII_SET_MONITOR_DESC", "The screen the game shows on when it fills the screen.",
			"L'écran sur lequel le jeu s'affiche en plein écran.",
			"Der Bildschirm, auf dem das Spiel im Vollbild läuft.",
			"Lo schermo su cui il gioco appare quando lo riempie.",
			"La pantalla en la que se muestra el juego cuando la ocupa entera.",
			"Экран, на котором игра идёт во весь экран.", "Ekran, na którym gra wyświetla się na pełnym ekranie.",
			"Obrazovka, na které se hra zobrazí přes celou obrazovku.",
			"A képernyő, amelyen a játék teljes képernyőn fut.", "ゲームを全画面表示するモニターです。", "게임을 전체 화면으로 표시할 모니터입니다.",
			"遊戲全螢幕顯示時所使用的螢幕。")
		.Add("REFII_SET_DISPLAY_ASPECT", "Aspect Ratio", "Format d'image", "Seitenverhältnis", "Rapporto d'aspetto",
			"Relación de aspecto", "Соотношение сторон", "Proporcje obrazu", "Poměr stran", "Képarány", "アスペクト比",
			"화면 비율", "長寬比")
		.Add("REFII_SET_DISPLAY_ASPECT_DESC",
			"The window's shape. The resolution list shows only the sizes of this shape.",
			"La forme de la fenêtre. La liste des résolutions ne montre que les tailles de ce format.",
			"Die Form des Fensters. Die Auflösungsliste zeigt nur Größen in dieser Form.",
			"La forma della finestra. L'elenco delle risoluzioni mostra solo le dimensioni con questa forma.",
			"La forma de la ventana. La lista de resoluciones solo muestra los tamaños con esta forma.",
			"Форма окна. В списке разрешений остаются только размеры с этим соотношением.",
			"Kształt okna. Lista rozdzielczości pokazuje tylko rozmiary o tych proporcjach.",
			"Tvar okna. Seznam rozlišení ukazuje jen velikosti s tímto poměrem.",
			"Az ablak alakja. A felbontások listája csak az ilyen arányú méreteket mutatja.",
			"ウィンドウの形です。解像度の一覧にはこの形のサイズだけが表示されます。", "창의 모양입니다. 해상도 목록에는 이 비율의 크기만 표시됩니다.", "視窗的形狀。解析度清單只列出此形狀的尺寸。")
		.Add("REFII_SET_UNFOCUSED_MAX_FPS", "Background Frame Rate Limit", "Limite d'images en arrière-plan",
			"Bildratenbegrenzung im Hintergrund", "Limite fotogrammi in background",
			"Límite de fotogramas en segundo plano", "Ограничение кадров в фоне", "Limit klatek w tle",
			"Omezení snímků na pozadí", "Képkockakorlát a háttérben", "バックグラウンドのフレームレート上限", "백그라운드 프레임 속도 제한",
			"背景畫面更新率上限")
		.Add("REFII_SET_UNFOCUSED_MAX_FPS_DESC",
			"The most frames drawn each second while you are in another window. A low limit saves power. Uncapped keeps the normal limit.",
			"Le nombre maximal d'images par seconde quand vous êtes dans une autre fenêtre. Une limite basse économise l'énergie. Illimité garde la limite normale.",
			"Die meisten Bilder pro Sekunde, während Sie in einem anderen Fenster sind. Eine niedrige Grenze spart Strom. Unbegrenzt behält die normale Grenze.",
			"Il massimo di fotogrammi al secondo mentre sei in un'altra finestra. Un limite basso fa risparmiare energia. Illimitato mantiene il limite normale.",
			"El máximo de fotogramas por segundo mientras estás en otra ventana. Un límite bajo ahorra energía. Sin límite mantiene el límite normal.",
			"Наибольшее число кадров в секунду, пока вы в другом окне. Низкий предел экономит энергию. «Без ограничения» оставляет обычный предел.",
			"Najwięcej klatek na sekundę, gdy jesteś w innym oknie. Niski limit oszczędza energię. Bez limitu zachowuje zwykły limit.",
			"Nejvíce snímků za sekundu, když jste v jiném okně. Nízký limit šetří energii. Bez omezení ponechá běžný limit.",
			"A másodpercenként rajzolt legtöbb képkocka, amíg másik ablakban vagy. Az alacsony korlát energiát takarít meg. A korlátlan a szokásos korlátot tartja.",
			"別のウィンドウを使っている間に1秒あたり描画する最大フレーム数です。低くすると電力を節約できます。無制限では通常の上限のままです。",
			"다른 창을 사용하는 동안 초당 그리는 최대 프레임 수입니다. 낮게 하면 전력을 아낍니다. 제한 없음은 평소 제한을 유지합니다.",
			"在其他視窗時每秒繪製的最多畫面數。較低的上限可省電。無上限則沿用一般上限。")
		.Add("REFII_SET_FPS_COUNTER", "Frame Rate Counter", "Compteur d'images par seconde", "Bildratenanzeige",
			"Contatore fotogrammi", "Contador de fotogramas", "Счётчик кадров", "Licznik klatek", "Počítadlo snímků",
			"Képkocka-számláló", "フレームレート表示", "프레임 속도 표시", "畫面更新率計數器")
		.Add("REFII_SET_FPS_COUNTER_DESC", "Shows the frames drawn each second in a corner of the screen.",
			"Affiche le nombre d'images par seconde dans un coin de l'écran.",
			"Zeigt die Bilder pro Sekunde in einer Bildschirmecke.",
			"Mostra i fotogrammi al secondo in un angolo dello schermo.",
			"Muestra los fotogramas por segundo en una esquina de la pantalla.",
			"Показывает число кадров в секунду в углу экрана.", "Pokazuje liczbę klatek na sekundę w rogu ekranu.",
			"Ukazuje počet snímků za sekundu v rohu obrazovky.",
			"A másodpercenkénti képkockák számát mutatja a képernyő sarkában.", "1秒あたりのフレーム数を画面の隅に表示します。",
			"초당 프레임 수를 화면 모서리에 표시합니다.", "在畫面角落顯示每秒繪製的畫面數。")
		.Add("REFII_SET_GRAPHICS_PRESET", "Graphics Preset", "Préréglage graphique", "Grafikvoreinstellung",
			"Preimpostazione grafica", "Ajuste gráfico predefinido", "Набор настроек графики",
			"Ustawienie wstępne grafiki", "Předvolba grafiky", "Grafikai előbeállítás", "グラフィックプリセット", "그래픽 프리셋",
			"圖形預設")
		.Add("REFII_SET_GRAPHICS_PRESET_DESC",
			"Sets every graphics option at once. Changing any one of them makes the preset Custom.",
			"Règle toutes les options graphiques d'un coup. Modifier l'une d'elles passe le préréglage en Personnalisé.",
			"Stellt alle Grafikoptionen auf einmal ein. Wird eine davon geändert, wird die Voreinstellung benutzerdefiniert.",
			"Imposta tutte le opzioni grafiche insieme. Cambiarne una rende la preimpostazione Personalizzata.",
			"Ajusta todas las opciones gráficas a la vez. Cambiar cualquiera lo convierte en Personalizado.",
			"Задаёт все параметры графики сразу. Если изменить любой из них, набор станет «Своё».",
			"Ustawia wszystkie opcje grafiki naraz. Zmiana którejkolwiek z nich zmienia ustawienie na Własne.",
			"Nastaví všechny možnosti grafiky najednou. Změna kterékoli z nich přepne předvolbu na Vlastní.",
			"Egyszerre állítja be az összes grafikai beállítást. Bármelyik módosításával az előbeállítás Egyéni lesz.",
			"すべてのグラフィック設定を一度に変更します。どれか一つを変えるとプリセットはカスタムになります。", "모든 그래픽 옵션을 한 번에 설정합니다. 하나라도 바꾸면 프리셋이 사용자 지정이 됩니다.",
			"一次設定所有圖形選項。變更其中任何一項會使預設變為自訂。")
		.Add("REFII_SET_RENDER_SCALER", "Upscaler", "Mise à l'échelle", "Hochskalierung", "Upscaler", "Reescalado",
			"Масштабирование", "Skalowanie", "Škálování", "Felskálázás", "アップスケーラー", "업스케일러", "放大技術")
		.Add("REFII_SET_RENDER_SCALER_DESC",
			"How the 3D world is enlarged to the window when it is drawn smaller. FSR 1.0 sharpens each frame; FSR 2.2 gathers detail over several frames and also smooths edges.",
			"Comment le monde 3D est agrandi à la taille de la fenêtre quand il est rendu plus petit. FSR 1.0 affine chaque image ; FSR 2.2 accumule les détails sur plusieurs images et lisse aussi les contours.",
			"Wie die 3D-Welt auf die Fenstergröße vergrößert wird, wenn sie kleiner gerendert wird. FSR 1.0 schärft jedes Bild; FSR 2.2 sammelt Details über mehrere Bilder und glättet auch Kanten.",
			"Come il mondo 3D viene ingrandito alla finestra quando è disegnato più piccolo. FSR 1.0 rende nitido ogni fotogramma; FSR 2.2 raccoglie dettagli su più fotogrammi e ammorbidisce anche i bordi.",
			"Cómo se amplía el mundo 3D a la ventana cuando se dibuja más pequeño. FSR 1.0 enfoca cada fotograma; FSR 2.2 acumula detalle en varios fotogramas y también suaviza los bordes.",
			"Как 3D-мир растягивается до размера окна, когда отрисовывается меньше. FSR 1.0 повышает резкость каждого кадра; FSR 2.2 собирает детали за несколько кадров и сглаживает края.",
			"Jak świat 3D jest powiększany do rozmiaru okna, gdy jest rysowany mniejszy. FSR 1.0 wyostrza każdą klatkę; FSR 2.2 zbiera szczegóły z kilku klatek i wygładza krawędzie.",
			"Jak se 3D svět zvětší na velikost okna, když se vykresluje menší. FSR 1.0 doostří každý snímek; FSR 2.2 sbírá detaily z více snímků a také vyhlazuje hrany.",
			"Hogyan nagyítja a játék a 3D világot az ablak méretére, ha kisebben rajzolja. Az FSR 1.0 minden képkockát élesít; az FSR 2.2 több képkockából gyűjt részleteket, és az éleket is simítja.",
			"3D世界を小さく描画したときにウィンドウの大きさへ拡大する方法です。FSR 1.0は各フレームを鮮明にし、FSR 2.2は複数フレームから細部を集めて輪郭も滑らかにします。",
			"3D 세계를 작게 그렸을 때 창 크기로 확대하는 방식입니다. FSR 1.0은 각 프레임을 선명하게 하고, FSR 2.2는 여러 프레임에서 세부를 모으며 가장자리도 매끄럽게 합니다.",
			"3D 世界以較小尺寸繪製時放大至視窗的方式。FSR 1.0 會銳化每個畫面；FSR 2.2 會從多個畫面累積細節，並同時平滑邊緣。")
		.Add("REFII_SET_FSR_QUALITY", "Upscaler Quality", "Qualité de la mise à l'échelle", "Hochskalierungsqualität",
			"Qualità upscaler", "Calidad del reescalado", "Качество масштабирования", "Jakość skalowania",
			"Kvalita škálování", "Felskálázás minősége", "アップスケール品質", "업스케일링 품질", "升頻品質")
		.Add("REFII_SET_FSR_QUALITY_DESC",
			"The size the 3D world is drawn at before FSR or DLSS enlarges it. Smaller is faster and softer. Custom uses the 3D Render Scale below.",
			"La taille à laquelle le monde 3D est rendu avant que FSR ou DLSS l'agrandisse. Plus petit est plus rapide et plus flou. Personnalisé utilise l'échelle de rendu 3D ci-dessous.",
			"Die Größe, in der die 3D-Welt gerendert wird, bevor FSR oder DLSS sie vergrößert. Kleiner ist schneller und weicher. Benutzerdefiniert nutzt die 3D-Renderskalierung unten.",
			"La dimensione a cui il mondo 3D viene disegnato prima che FSR o DLSS lo ingrandisca. Più piccola è più veloce e morbida. Personalizzata usa la scala di rendering 3D qui sotto.",
			"El tamaño al que se dibuja el mundo 3D antes de que FSR o DLSS lo amplíe. Más pequeño es más rápido y suave. Personalizado usa la escala de renderizado 3D de abajo.",
			"Размер, в котором рисуется 3D-мир до увеличения FSR или DLSS. Меньше — быстрее и мягче. «Своё» использует масштаб 3D-рендеринга ниже.",
			"Rozmiar, w jakim rysowany jest świat 3D, zanim FSR lub DLSS go powiększy. Mniejszy jest szybszy i bardziej miękki. Własne używa skali renderowania 3D poniżej.",
			"Velikost, ve které se 3D svět vykreslí, než ho FSR nebo DLSS zvětší. Menší je rychlejší a měkčí. Vlastní použije měřítko vykreslování 3D níže.",
			"A méret, amelyben a 3D világ rajzolódik, mielőtt az FSR vagy a DLSS felnagyítja. A kisebb gyorsabb és lágyabb. Az Egyéni az alábbi 3D renderelési méretet használja.",
			"FSRやDLSSで拡大する前に3D世界を描画する大きさです。小さいほど速く、柔らかくなります。カスタムでは下の3D描画スケールを使います。",
			"FSR 또는 DLSS로 확대하기 전에 3D 세계를 그리는 크기입니다. 작을수록 빠르고 부드러워집니다. 사용자 지정은 아래 3D 렌더링 배율을 사용합니다.",
			"FSR 或 DLSS 放大前 3D 世界的繪製尺寸。越小越快也越柔和。自訂會使用下方的 3D 算繪比例。")
		.Add("REFII_SET_RENDER_SCALE_PERCENT", "3D Render Scale", "Échelle de rendu 3D", "3D-Renderskalierung",
			"Scala di rendering 3D", "Escala de renderizado 3D", "Масштаб 3D-рендеринга", "Skala renderowania 3D",
			"Měřítko vykreslování 3D", "3D renderelési méret", "3D描画スケール", "3D 렌더링 배율", "3D 算繪比例")
		.Add("REFII_SET_RENDER_SCALE_PERCENT_DESC",
			"Draws the 3D world at this share of the window and enlarges it; menus and text stay sharp. Below 100% is faster; above 100% is sharper and slower.",
			"Rend le monde 3D à cette proportion de la fenêtre puis l'agrandit ; les menus et le texte restent nets. Sous 100 % c'est plus rapide ; au-dessus, plus net et plus lent.",
			"Rendert die 3D-Welt in diesem Anteil der Fenstergröße und vergrößert sie; Menüs und Text bleiben scharf. Unter 100 % ist schneller, darüber schärfer und langsamer.",
			"Disegna il mondo 3D a questa percentuale della finestra e lo ingrandisce; menu e testo restano nitidi. Sotto il 100% è più veloce; sopra è più nitido e lento.",
			"Dibuja el mundo 3D a esta proporción de la ventana y lo amplía; los menús y el texto siguen nítidos. Por debajo del 100 % es más rápido; por encima, más nítido y lento.",
			"Рисует 3D-мир в этой доле от размера окна и растягивает его; меню и текст остаются чёткими. Ниже 100% быстрее, выше — чётче и медленнее.",
			"Rysuje świat 3D w takiej części rozmiaru okna i go powiększa; menu i tekst pozostają ostre. Poniżej 100% jest szybciej, powyżej ostrzej i wolniej.",
			"Vykreslí 3D svět v tomto podílu velikosti okna a zvětší ho; nabídky a text zůstanou ostré. Pod 100 % je rychlejší, nad 100 % ostřejší a pomalejší.",
			"A 3D világot az ablak ekkora részében rajzolja, majd felnagyítja; a menük és a szöveg élesek maradnak. 100% alatt gyorsabb, fölötte élesebb és lassabb.",
			"3D世界をウィンドウに対するこの割合で描画して拡大します。メニューと文字は鮮明なままです。100%未満は速く、100%超は鮮明で重くなります。",
			"3D 세계를 창 크기의 이 비율로 그린 뒤 확대합니다. 메뉴와 글자는 선명하게 유지됩니다. 100% 미만은 빠르고, 100% 초과는 선명하지만 느립니다.",
			"以視窗的此比例繪製 3D 世界再放大；選單與文字保持清晰。低於 100% 較快；高於 100% 更清晰但較慢。")
		.Add("REFII_SET_TAA", "Temporal Anti-Aliasing", "Anticrénelage temporel", "Temporales Anti-Aliasing",
			"Anti-aliasing temporale", "Antialiasing temporal", "Временное сглаживание", "Wygładzanie czasowe",
			"Časové vyhlazování", "Időbeli élsimítás", "テンポラルアンチエイリアス", "시간적 안티앨리어싱", "時間反鋸齒")
		.Add("REFII_SET_TAA_DESC",
			"Blends recent frames to remove shimmer on fine detail. Softens the picture a little and can trail in fast motion.",
			"Mélange les images récentes pour supprimer le scintillement des détails fins. Adoucit un peu l'image et peut laisser des traînées en mouvement rapide.",
			"Mischt die letzten Bilder, um Flimmern feiner Details zu beseitigen. Macht das Bild etwas weicher und kann bei schneller Bewegung nachziehen.",
			"Fonde i fotogrammi recenti per eliminare lo sfarfallio dei dettagli fini. Ammorbidisce un po' l'immagine e può lasciare scie nei movimenti rapidi.",
			"Mezcla los fotogramas recientes para eliminar el parpadeo de los detalles finos. Suaviza un poco la imagen y puede dejar estelas en movimientos rápidos.",
			"Смешивает последние кадры, убирая мерцание мелких деталей. Слегка смягчает картинку и может оставлять шлейф при быстром движении.",
			"Łączy ostatnie klatki, by usunąć migotanie drobnych szczegółów. Lekko zmiękcza obraz i może zostawiać smugi przy szybkim ruchu.",
			"Míchá poslední snímky, aby odstranilo třpytění jemných detailů. Trochu změkčí obraz a při rychlém pohybu může zanechávat stopy.",
			"Összemossa a legutóbbi képkockákat, hogy eltüntesse a finom részletek vibrálását. Kissé lágyítja a képet, és gyors mozgásnál elmosódást hagyhat.",
			"直近のフレームを合成して細部のちらつきを除きます。画像がわずかに柔らかくなり、速い動きで残像が出ることがあります。",
			"최근 프레임을 섞어 미세한 디테일의 깜박임을 없앱니다. 화면이 약간 부드러워지고 빠른 움직임에서 잔상이 생길 수 있습니다.",
			"混合最近的畫面以消除細節閃爍。畫面會稍微柔化，快速移動時可能出現殘影。")
		.Add("REFII_SET_SCREEN_SPACE_AA", "Post-Process Anti-Aliasing", "Anticrénelage en post-traitement",
			"Anti-Aliasing per Nachbearbeitung", "Anti-aliasing in post-elaborazione", "Antialiasing de posprocesado",
			"Сглаживание постобработкой", "Wygładzanie w postprocesie", "Vyhlazování v postprocesu",
			"Utófeldolgozásos élsimítás", "ポストプロセスアンチエイリアス", "후처리 안티앨리어싱", "後製反鋸齒")
		.Add("REFII_SET_SCREEN_SPACE_AA_DESC",
			"Smooths every edge after the frame is drawn, at a small cost. FXAA is cheapest and softest; SMAA keeps more detail.",
			"Lisse tous les contours une fois l'image rendue, pour un faible coût. FXAA est le moins coûteux et le plus flou ; SMAA garde plus de détails.",
			"Glättet alle Kanten nach dem Rendern des Bildes, bei geringen Kosten. FXAA ist am günstigsten und weichsten; SMAA erhält mehr Details.",
			"Ammorbidisce ogni bordo dopo che il fotogramma è disegnato, con un piccolo costo. FXAA è il più leggero e morbido; SMAA conserva più dettagli.",
			"Suaviza todos los bordes una vez dibujado el fotograma, con un coste pequeño. FXAA es el más barato y suave; SMAA conserva más detalle.",
			"Сглаживает все края после отрисовки кадра при небольших затратах. FXAA дешевле и мягче всего; SMAA сохраняет больше деталей.",
			"Wygładza wszystkie krawędzie po narysowaniu klatki niewielkim kosztem. FXAA jest najtańsze i najmiększe; SMAA zachowuje więcej szczegółów.",
			"Vyhladí všechny hrany po vykreslení snímku za malou cenu. FXAA je nejlevnější a nejměkčí; SMAA zachová víc detailů.",
			"A képkocka megrajzolása után simítja az összes élt, kis költséggel. Az FXAA a legolcsóbb és leglágyabb; az SMAA több részletet megőriz.",
			"フレーム描画後にすべての輪郭を少ない負荷で滑らかにします。FXAAは最も軽く柔らかく、SMAAは細部をより残します。",
			"프레임을 그린 뒤 모든 가장자리를 적은 비용으로 매끄럽게 합니다. FXAA는 가장 가볍고 부드러우며 SMAA는 디테일을 더 살립니다.",
			"在畫面繪製後以少許代價平滑所有邊緣。FXAA 最省效能也最柔和；SMAA 保留較多細節。")
		.Add("REFII_SET_MSAA", "Multisample Anti-Aliasing", "Anticrénelage multi-échantillon",
			"Multisample-Anti-Aliasing", "Anti-aliasing multicampione", "Antialiasing multimuestra",
			"Мультисэмплинг (MSAA)", "Wygładzanie wielopróbkowe", "Vícevzorkové vyhlazování", "Többmintás élsimítás",
			"マルチサンプルアンチエイリアス", "멀티샘플 안티앨리어싱", "多重取樣反鋸齒")
		.Add("REFII_SET_MSAA_DESC",
			"Smooths the edges of objects. Higher costs more graphics memory speed; it does not remove shimmer inside a surface.",
			"Lisse les contours des objets. Plus élevé sollicite davantage la mémoire graphique ; ne supprime pas le scintillement à l'intérieur d'une surface.",
			"Glättet die Kanten von Objekten. Höher kostet mehr Grafikspeicherbandbreite; Flimmern innerhalb einer Fläche bleibt.",
			"Ammorbidisce i bordi degli oggetti. Più alto richiede più banda della memoria grafica; non elimina lo sfarfallio all'interno di una superficie.",
			"Suaviza los bordes de los objetos. Más alto consume más ancho de banda de memoria gráfica; no elimina el parpadeo dentro de una superficie.",
			"Сглаживает края объектов. Чем выше, тем больше нагрузка на видеопамять; мерцание внутри поверхности не убирает.",
			"Wygładza krawędzie obiektów. Wyżej obciąża bardziej pamięć graficzną; nie usuwa migotania wewnątrz powierzchni.",
			"Vyhlazuje hrany objektů. Vyšší víc zatíží grafickou paměť; neodstraní třpytění uvnitř povrchu.",
			"Simítja a tárgyak éleit. A magasabb jobban terheli a videomemóriát; a felületen belüli vibrálást nem szünteti meg.",
			"物体の輪郭を滑らかにします。高いほどグラフィックメモリの負荷が増えます。面の内側のちらつきは除けません。",
			"물체의 가장자리를 매끄럽게 합니다. 높을수록 그래픽 메모리 부담이 커지며, 표면 안쪽의 깜박임은 없애지 못합니다.", "平滑物體的邊緣。越高越吃顯示記憶體頻寬；無法消除表面內部的閃爍。")
		.Add("REFII_SET_ANISOTROPIC_FILTERING", "Anisotropic Filtering", "Filtrage anisotrope", "Anisotrope Filterung",
			"Filtro anisotropico", "Filtrado anisotrópico", "Анизотропная фильтрация", "Filtrowanie anizotropowe",
			"Anizotropní filtrování", "Anizotróp szűrés", "異方性フィルタリング", "비등방성 필터링", "非等向性過濾")
		.Add("REFII_SET_ANISOTROPIC_FILTERING_DESC",
			"Keeps textures sharp on surfaces seen at a slant, such as roads and floors running away from you.",
			"Garde les textures nettes sur les surfaces vues de biais, comme les routes et les sols qui s'éloignent.",
			"Hält Texturen auf schräg gesehenen Flächen scharf, etwa Straßen und Böden, die von Ihnen wegführen.",
			"Mantiene nitide le texture sulle superfici viste di sbieco, come strade e pavimenti che si allontanano.",
			"Mantiene nítidas las texturas en superficies vistas en ángulo, como caminos y suelos que se alejan.",
			"Сохраняет чёткость текстур на поверхностях под углом, например на уходящих вдаль дорогах и полах.",
			"Utrzymuje ostrość tekstur na powierzchniach widzianych pod kątem, np. oddalających się drogach i podłogach.",
			"Udržuje textury ostré na plochách viděných šikmo, jako jsou cesty a podlahy vedoucí do dálky.",
			"Élesen tartja a textúrákat a ferdén látott felületeken, például a távolodó utakon és padlókon.",
			"道や床のように斜めから見る面のテクスチャを鮮明に保ちます。", "멀어지는 길이나 바닥처럼 비스듬히 보이는 표면의 텍스처를 선명하게 유지합니다.",
			"讓斜看的表面（例如延伸遠去的道路和地板）上的材質保持清晰。")
		.Add("REFII_SET_SCREEN_SPACE_AO", "Ambient Occlusion", "Occlusion ambiante", "Umgebungsverdeckung",
			"Occlusione ambientale", "Oclusión ambiental", "Фоновое затенение", "Okluzja otoczenia",
			"Okolní zastínění", "Környezeti takarás", "アンビエントオクルージョン", "앰비언트 오클루전", "環境光遮蔽")
		.Add("REFII_SET_SCREEN_SPACE_AO_DESC",
			"Darkens corners, creases and the places where objects meet, so they sit in the world.",
			"Assombrit les coins, les plis et les points de contact entre objets pour mieux les ancrer dans le monde.",
			"Verdunkelt Ecken, Falten und Berührungsstellen von Objekten, damit sie in der Welt verankert wirken.",
			"Scurisce angoli, pieghe e punti di contatto tra oggetti, così sembrano poggiare nel mondo.",
			"Oscurece esquinas, pliegues y los puntos donde se tocan los objetos, para que se asienten en el mundo.",
			"Затемняет углы, складки и места соприкосновения предметов, чтобы они естественно стояли в мире.",
			"Przyciemnia narożniki, zagłębienia i miejsca styku obiektów, by osadzić je w świecie.",
			"Ztmaví rohy, záhyby a místa, kde se předměty dotýkají, aby lépe seděly ve světě.",
			"Sötétíti a sarkokat, a hajlatokat és a tárgyak érintkezési pontjait, hogy beleilleszkedjenek a világba.",
			"角やくぼみ、物が接する部分を暗くして、世界になじませます。", "모서리와 틈, 물체가 맞닿는 곳을 어둡게 해 세계에 자연스럽게 자리 잡게 합니다.",
			"讓角落、縫隙與物體相接處變暗，使物體更融入世界。")
		.Add("REFII_SET_SSAO_QUALITY", "Ambient Occlusion Quality", "Qualité de l'occlusion ambiante",
			"Qualität der Umgebungsverdeckung", "Qualità occlusione ambientale", "Calidad de la oclusión ambiental",
			"Качество фонового затенения", "Jakość okluzji otoczenia", "Kvalita okolního zastínění",
			"Környezeti takarás minősége", "アンビエントオクルージョン品質", "앰비언트 오클루전 품질", "環境光遮蔽品質")
		.Add("REFII_SET_SSAO_QUALITY_DESC",
			"How finely ambient occlusion is traced. Higher is more accurate and slower. Auto follows the world's baked shading.",
			"La finesse du calcul de l'occlusion ambiante. Plus élevé est plus précis et plus lent. Auto suit l'ombrage précalculé du monde.",
			"Wie fein die Umgebungsverdeckung berechnet wird. Höher ist genauer und langsamer. Auto folgt der vorberechneten Schattierung der Welt.",
			"Quanto finemente viene calcolata l'occlusione ambientale. Più alta è più precisa e lenta. Auto segue l'ombreggiatura precalcolata del mondo.",
			"Con qué detalle se calcula la oclusión ambiental. Más alta es más precisa y lenta. Automático sigue el sombreado precalculado del mundo.",
			"Насколько подробно рассчитывается фоновое затенение. Выше — точнее и медленнее. «Авто» следует заранее рассчитанному затенению мира.",
			"Jak dokładnie liczona jest okluzja otoczenia. Wyżej jest dokładniej i wolniej. Auto podąża za wstępnie wyliczonym cieniowaniem świata.",
			"Jak jemně se okolní zastínění počítá. Vyšší je přesnější a pomalejší. Automaticky se řídí předpočítaným stínováním světa.",
			"Milyen finoman számolja a játék a környezeti takarást. A magasabb pontosabb és lassabb. Az automatikus a világ előre számolt árnyékolását követi.",
			"アンビエントオクルージョンを計算する細かさです。高いほど正確で重くなります。自動では世界のベイク済み陰影に合わせます。",
			"앰비언트 오클루전을 계산하는 세밀함입니다. 높을수록 정확하지만 느립니다. 자동은 세계의 미리 계산된 음영을 따릅니다.",
			"環境光遮蔽計算的精細程度。越高越準確也越慢。自動會依照世界預先烘焙的陰影。")
		.Add("REFII_SET_SDFGI_ENABLED", "Global Illumination", "Illumination globale", "Globale Beleuchtung",
			"Illuminazione globale", "Iluminación global", "Глобальное освещение", "Oświetlenie globalne",
			"Globální osvětlení", "Globális megvilágítás", "グローバルイルミネーション", "전역 조명", "全域光照")
		.Add("REFII_SET_SDFGI_ENABLED_DESC",
			"Light that bounces off the sky and surfaces into shaded places. Off is much faster on a laptop's built-in graphics.",
			"La lumière renvoyée par le ciel et les surfaces dans les zones d'ombre. Désactivé est bien plus rapide sur la puce graphique intégrée d'un portable.",
			"Licht, das vom Himmel und von Flächen in schattige Bereiche zurückgeworfen wird. Aus ist auf integrierter Laptop-Grafik deutlich schneller.",
			"La luce che rimbalza dal cielo e dalle superfici nelle zone in ombra. Disattivo è molto più veloce sulla grafica integrata di un portatile.",
			"La luz que rebota del cielo y las superficies hacia las zonas en sombra. Desactivado es mucho más rápido con la gráfica integrada de un portátil.",
			"Свет, отражённый от неба и поверхностей в затенённые места. Выключение заметно ускоряет игру на встроенной графике ноутбука.",
			"Światło odbite od nieba i powierzchni w zacienione miejsca. Wyłączenie jest znacznie szybsze na zintegrowanej grafice laptopa.",
			"Světlo odražené od oblohy a povrchů do stinných míst. Vypnuto je mnohem rychlejší na integrované grafice notebooku.",
			"Az égboltról és a felületekről az árnyékos helyekre visszaverődő fény. Kikapcsolva sokkal gyorsabb egy laptop beépített grafikáján.",
			"空や物の表面から日陰へ跳ね返る光です。ノートPCの内蔵グラフィックではオフにするとかなり速くなります。",
			"하늘과 표면에서 그늘진 곳으로 튕겨 들어오는 빛입니다. 노트북 내장 그래픽에서는 끄면 훨씬 빨라집니다.", "從天空與表面反彈進陰影處的光線。在筆電內建顯示晶片上關閉會快很多。")
		.Add("REFII_SET_VOLUMETRIC_FOG", "Volumetric Fog", "Brouillard volumétrique", "Volumetrischer Nebel",
			"Nebbia volumetrica", "Niebla volumétrica", "Объёмный туман", "Mgła wolumetryczna", "Objemová mlha",
			"Volumetrikus köd", "ボリュメトリックフォグ", "볼류메트릭 안개", "體積霧")
		.Add("REFII_SET_VOLUMETRIC_FOG_DESC",
			"Lets lamps, the sun and the moon light the fog, making shafts of light.",
			"Permet aux lampes, au soleil et à la lune d'éclairer le brouillard, créant des rais de lumière.",
			"Lässt Lampen, Sonne und Mond den Nebel erhellen und Lichtstrahlen bilden.",
			"Permette a lampade, sole e luna di illuminare la nebbia, creando fasci di luce.",
			"Permite que las lámparas, el sol y la luna iluminen la niebla y formen haces de luz.",
			"Позволяет фонарям, солнцу и луне освещать туман, создавая лучи света.",
			"Pozwala lampom, słońcu i księżycowi oświetlać mgłę, tworząc smugi światła.",
			"Nechá lampy, slunce a měsíc prosvítit mlhu a vytvořit paprsky světla.",
			"A lámpák, a nap és a hold megvilágítják a ködöt, és fénynyalábokat hoznak létre.",
			"ランプや太陽、月が霧を照らし、光の筋を作ります。", "램프와 해, 달이 안개를 비춰 빛줄기를 만듭니다.", "讓燈火、太陽和月亮照亮霧氣，形成光束。")
		.Add("REFII_SET_SUN_SHADOWS", "Sun Shadows", "Ombres du soleil", "Sonnenschatten", "Ombre del sole",
			"Sombras del sol", "Тени от солнца", "Cienie słońca", "Stíny slunce", "Napárnyékok", "太陽の影", "태양 그림자",
			"太陽陰影")
		.Add("REFII_SET_SUN_SHADOWS_DESC",
			"Lets the sun and moon cast moving shadows. Off uses only the shadows painted into the world.",
			"Permet au soleil et à la lune de projeter des ombres mobiles. Désactivé n'utilise que les ombres peintes dans le monde.",
			"Lässt Sonne und Mond bewegliche Schatten werfen. Aus nutzt nur die in die Welt gemalten Schatten.",
			"Permette a sole e luna di proiettare ombre in movimento. Disattivo usa solo le ombre dipinte nel mondo.",
			"Permite que el sol y la luna proyecten sombras en movimiento. Desactivado usa solo las sombras pintadas en el mundo.",
			"Солнце и луна отбрасывают подвижные тени. При выключении остаются только тени, нарисованные в мире.",
			"Słońce i księżyc rzucają ruchome cienie. Wyłączone używa tylko cieni namalowanych w świecie.",
			"Slunce a měsíc vrhají pohyblivé stíny. Vypnuto použije jen stíny namalované ve světě.",
			"A nap és a hold mozgó árnyékot vet. Kikapcsolva csak a világba festett árnyékok maradnak.",
			"太陽と月が動く影を落とします。オフでは世界に描き込まれた影だけを使います。", "해와 달이 움직이는 그림자를 드리웁니다. 끄면 세계에 그려진 그림자만 사용합니다.",
			"讓太陽和月亮投射會移動的陰影。關閉時只使用畫在世界中的陰影。")
		.Add("REFII_SET_PLACED_LIGHT_SHADOWS", "Lamp Shadows", "Ombres des lampes", "Lampenschatten",
			"Ombre delle lampade", "Sombras de las lámparas", "Тени от фонарей", "Cienie lamp", "Stíny lamp",
			"Lámpaárnyékok", "ランプの影", "램프 그림자", "燈火陰影")
		.Add("REFII_SET_PLACED_LIGHT_SHADOWS_DESC", "Lets nearby torches and lamps cast moving shadows.",
			"Permet aux torches et lampes proches de projeter des ombres mobiles.",
			"Lässt nahe Fackeln und Lampen bewegliche Schatten werfen.",
			"Permette a torce e lampade vicine di proiettare ombre in movimento.",
			"Permite que las antorchas y lámparas cercanas proyecten sombras en movimiento.",
			"Ближайшие факелы и фонари отбрасывают подвижные тени.",
			"Pobliskie pochodnie i lampy rzucają ruchome cienie.", "Blízké pochodně a lampy vrhají pohyblivé stíny.",
			"A közeli fáklyák és lámpák mozgó árnyékot vetnek.", "近くの松明やランプが動く影を落とします。",
			"가까운 횃불과 램프가 움직이는 그림자를 드리웁니다.", "讓附近的火把和燈火投射會移動的陰影。")
		.Add("REFII_SET_PLACED_SHADOW_LIMIT", "Lamp Shadow Limit", "Limite d'ombres des lampes",
			"Lampenschatten-Grenze", "Limite ombre delle lampade", "Límite de sombras de lámparas",
			"Предел теней от фонарей", "Limit cieni lamp", "Limit stínů lamp", "Lámpaárnyék-korlát", "ランプの影の上限",
			"램프 그림자 제한", "燈火陰影上限")
		.Add("REFII_SET_PLACED_SHADOW_LIMIT_DESC",
			"How many nearby lamps may cast shadows at once. More looks richer and costs more.",
			"Le nombre de lampes proches pouvant projeter des ombres en même temps. Plus est plus beau et plus coûteux.",
			"Wie viele nahe Lampen gleichzeitig Schatten werfen dürfen. Mehr sieht reicher aus und kostet mehr.",
			"Quante lampade vicine possono proiettare ombre insieme. Di più è più ricco e più costoso.",
			"Cuántas lámparas cercanas pueden proyectar sombras a la vez. Más se ve mejor y cuesta más.",
			"Сколько ближайших фонарей могут отбрасывать тени одновременно. Больше — богаче, но тяжелее.",
			"Ile pobliskich lamp może jednocześnie rzucać cienie. Więcej wygląda bogaciej i kosztuje więcej.",
			"Kolik blízkých lamp smí vrhat stíny najednou. Víc vypadá bohatěji a stojí víc výkonu.",
			"Hány közeli lámpa vethet árnyékot egyszerre. A több gazdagabb, de többe kerül.",
			"同時に影を落とせる近くのランプの数です。多いほど豊かになり、負荷も増えます。", "동시에 그림자를 드리울 수 있는 가까운 램프 수입니다. 많을수록 풍부하지만 부담이 큽니다.",
			"同時可投射陰影的附近燈火數量。越多越豐富，也越吃效能。")
		.Add("REFII_SET_WATER_QUALITY", "Water Quality", "Qualité de l'eau", "Wasserqualität", "Qualità dell'acqua",
			"Calidad del agua", "Качество воды", "Jakość wody", "Kvalita vody", "Vízminőség", "水の品質", "물 품질", "水面品質")
		.Add("REFII_SET_WATER_QUALITY_DESC",
			"Reflections, ripples and shore detail on water. Higher looks richer and costs more.",
			"Reflets, ondulations et détails des rivages. Plus élevé est plus beau et plus coûteux.",
			"Spiegelungen, Wellen und Uferdetails des Wassers. Höher sieht reicher aus und kostet mehr.",
			"Riflessi, increspature e dettagli delle rive. Più alta è più ricca e più costosa.",
			"Reflejos, ondas y detalle de la orilla en el agua. Más alta se ve mejor y cuesta más.",
			"Отражения, рябь и детали берега на воде. Выше — богаче, но тяжелее.",
			"Odbicia, zmarszczki i szczegóły brzegów na wodzie. Wyżej wygląda bogaciej i kosztuje więcej.",
			"Odrazy, vlnky a detaily břehů na vodě. Vyšší vypadá bohatěji a stojí víc výkonu.",
			"Tükröződések, fodrozódás és partrészletek a vízen. A magasabb gazdagabb, de többe kerül.",
			"水面の映り込み、波紋、岸辺の細部です。高いほど豊かになり、負荷も増えます。", "물의 반사, 물결, 물가의 디테일입니다. 높을수록 풍부하지만 부담이 큽니다.",
			"水面的倒影、漣漪與岸邊細節。越高越豐富，也越吃效能。")
		.Add("REFII_SET_BLOOM_SCALE", "Bloom", "Flou lumineux", "Bloom", "Bagliore", "Resplandor", "Свечение",
			"Poświata", "Záře", "Ragyogás", "ブルーム", "블룸", "光暈")
		.Add("REFII_SET_BLOOM_SCALE_DESC",
			"How much bright places glow. Off removes the glow; the sun, the moon and lamps still shine.",
			"L'intensité du halo des zones claires. Désactivé supprime le halo ; le soleil, la lune et les lampes brillent toujours.",
			"Wie stark helle Stellen leuchten. Aus entfernt das Leuchten; Sonne, Mond und Lampen strahlen weiter.",
			"Quanto brillano le zone luminose. Disattivo toglie il bagliore; sole, luna e lampade risplendono comunque.",
			"Cuánto brillan las zonas claras. Desactivado lo quita; el sol, la luna y las lámparas siguen brillando.",
			"Насколько светятся яркие места. При выключении свечения нет; солнце, луна и фонари всё равно сияют.",
			"Jak mocno świecą jasne miejsca. Wyłączone usuwa poświatę; słońce, księżyc i lampy nadal lśnią.",
			"Jak silně září světlá místa. Vypnuto záři odstraní; slunce, měsíc a lampy svítí dál.",
			"Mennyire ragyognak a világos helyek. Kikapcsolva nincs ragyogás; a nap, a hold és a lámpák továbbra is fénylenek.",
			"明るい場所がどれだけ輝くかです。オフで輝きを消しますが、太陽、月、ランプは光ったままです。", "밝은 곳이 얼마나 빛나는지 정합니다. 끄면 빛 번짐이 사라지지만 해, 달, 램프는 계속 빛납니다.",
			"明亮處的光暈強度。關閉會移除光暈；太陽、月亮與燈火依然發亮。")
		.Add("REFII_SET_HDR_OUTPUT", "HDR Output", "Sortie HDR", "HDR-Ausgabe", "Uscita HDR", "Salida HDR",
			"Вывод HDR", "Wyjście HDR", "Výstup HDR", "HDR-kimenet", "HDR出力", "HDR 출력", "HDR 輸出")
		.Add("REFII_SET_HDR_OUTPUT_DESC",
			"On a screen with HDR, shows highlights brighter than ordinary white. Everything else looks the same. Has no effect where the screen has no HDR.",
			"Sur un écran HDR, affiche les hautes lumières plus vives que le blanc ordinaire. Le reste ne change pas. Sans effet sur un écran sans HDR.",
			"Zeigt auf einem HDR-Bildschirm Lichter heller als normales Weiß. Alles andere bleibt gleich. Ohne Wirkung auf Bildschirmen ohne HDR.",
			"Su uno schermo HDR mostra le luci più brillanti del bianco normale. Il resto non cambia. Nessun effetto se lo schermo non ha HDR.",
			"En una pantalla HDR muestra las luces más brillantes que el blanco normal. Lo demás no cambia. Sin efecto si la pantalla no tiene HDR.",
			"На экране с HDR показывает блики ярче обычного белого. Всё остальное не меняется. Без HDR на экране не действует.",
			"Na ekranie z HDR pokazuje światła jaśniejsze niż zwykła biel. Reszta wygląda tak samo. Bez HDR na ekranie nie działa.",
			"Na obrazovce s HDR ukáže světla jasnější než běžná bílá. Vše ostatní vypadá stejně. Bez HDR na obrazovce nemá účinek.",
			"HDR-képernyőn a csúcsfényeket a szokásos fehérnél fényesebben mutatja. Minden más ugyanúgy néz ki. HDR nélküli képernyőn nincs hatása.",
			"HDR対応の画面で、明るい部分を通常の白より明るく表示します。それ以外は変わりません。HDRのない画面では効果がありません。",
			"HDR 화면에서 밝은 부분을 일반 흰색보다 밝게 표시합니다. 나머지는 그대로입니다. HDR이 없는 화면에서는 효과가 없습니다.",
			"在支援 HDR 的螢幕上，讓亮部比一般白色更亮。其他部分不變。螢幕不支援 HDR 時沒有效果。")
		.Add("REFII_CONTROLS_KEY_PERF_OVERLAY", "Performance overlay", "Affichage des performances",
			"Leistungsanzeige", "Overlay prestazioni", "Superposición de rendimiento", "Оверлей производительности",
			"Nakładka wydajności", "Překryv výkonu", "Teljesítmény-kijelző", "パフォーマンス表示", "성능 오버레이", "效能資訊疊加")
		.Add("REFII_SET_PERF_OVERLAY_MODE", "Performance Overlay Layout",
			"Disposition de l'affichage des performances", "Layout der Leistungsanzeige", "Layout overlay prestazioni",
			"Diseño de la superposición de rendimiento", "Вид оверлея производительности", "Układ nakładki wydajności",
			"Rozvržení překryvu výkonu", "Teljesítmény-kijelző elrendezése", "パフォーマンス表示のレイアウト", "성능 오버레이 레이아웃",
			"效能資訊疊加版面")
		.Add("REFII_SET_PERF_OVERLAY_MODE_DESC",
			"Compact: one line with the frame rate. Detailed: every reading. Graph: frame times over the last few seconds, with the 1% and 0.1% lows (the slowest frames).",
			"Compact : une ligne avec le nombre d'images par seconde. Détaillé : toutes les mesures. Graphique : la durée des images sur les dernières secondes, avec les 1 % et 0,1 % les plus bas (les images les plus lentes).",
			"Kompakt: eine Zeile mit der Bildrate. Ausführlich: alle Messwerte. Diagramm: die Bildzeiten der letzten Sekunden mit den 1-%- und 0,1-%-Tiefs (die langsamsten Bilder).",
			"Compatto: una riga con i fotogrammi al secondo. Dettagliato: tutte le misure. Grafico: i tempi dei fotogrammi degli ultimi secondi, con i minimi all'1% e allo 0,1% (i fotogrammi più lenti).",
			"Compacto: una línea con los fotogramas por segundo. Detallado: todas las medidas. Gráfico: los tiempos de fotograma de los últimos segundos, con los mínimos del 1 % y del 0,1 % (los fotogramas más lentos).",
			"Компактный: одна строка с частотой кадров. Подробный: все показатели. График: время кадров за последние секунды с 1% и 0,1% минимумами (самые медленные кадры).",
			"Kompaktowy: jedna linia z liczbą klatek. Szczegółowy: wszystkie odczyty. Wykres: czasy klatek z ostatnich sekund z minimami 1% i 0,1% (najwolniejsze klatki).",
			"Kompaktní: jeden řádek se snímkovou frekvencí. Podrobné: všechny údaje. Graf: časy snímků za posledních pár sekund s minimy 1 % a 0,1 % (nejpomalejší snímky).",
			"Tömör: egy sor a képkockasebességgel. Részletes: minden mérés. Grafikon: az utóbbi néhány másodperc képkockaidői az 1%-os és 0,1%-os mélypontokkal (a leglassabb képkockák).",
			"コンパクト：フレームレートを1行で表示。詳細：すべての計測値。グラフ：直近数秒のフレーム時間と、1%・0.1%の最低値（最も遅いフレーム）。",
			"간단히: 프레임 속도를 한 줄로 표시. 자세히: 모든 측정값. 그래프: 최근 몇 초의 프레임 시간과 1%, 0.1% 최저치(가장 느린 프레임).",
			"精簡：以一行顯示畫面更新率。詳細：所有數據。圖表：最近幾秒的畫面時間，以及 1% 與 0.1% 最低值（最慢的畫面）。")
		.Add("REFII_SET_PERF_OVERLAY_MODE_COMPACT", "Compact", "Compact", "Kompakt", "Compatto", "Compacto",
			"Компактный", "Kompaktowy", "Kompaktní", "Tömör", "コンパクト", "간단히", "精簡")
		.Add("REFII_SET_PERF_OVERLAY_MODE_DETAILED", "Detailed", "Détaillé", "Ausführlich", "Dettagliato", "Detallado",
			"Подробный", "Szczegółowy", "Podrobné", "Részletes", "詳細", "자세히", "詳細")
		.Add("REFII_SET_PERF_OVERLAY_MODE_GRAPH", "Graph", "Graphique", "Diagramm", "Grafico", "Gráfico", "График",
			"Wykres", "Graf", "Grafikon", "グラフ", "그래프", "圖表")
		.Add("REFII_SET_PERF_OVERLAY_CORNER", "Performance Overlay Corner", "Coin de l'affichage des performances",
			"Ecke der Leistungsanzeige", "Angolo overlay prestazioni", "Esquina de la superposición de rendimiento",
			"Угол оверлея производительности", "Narożnik nakładki wydajności", "Roh překryvu výkonu",
			"Teljesítmény-kijelző sarka", "パフォーマンス表示の位置", "성능 오버레이 위치", "效能資訊疊加位置")
		.Add("REFII_SET_PERF_OVERLAY_CORNER_DESC", "The corner of the screen the performance overlay stands in.",
			"Le coin de l'écran où se place l'affichage des performances.",
			"Die Bildschirmecke, in der die Leistungsanzeige steht.",
			"L'angolo dello schermo in cui compare l'overlay prestazioni.",
			"La esquina de la pantalla donde aparece la superposición de rendimiento.",
			"Угол экрана, в котором показывается оверлей производительности.",
			"Narożnik ekranu, w którym pojawia się nakładka wydajności.",
			"Roh obrazovky, ve kterém se překryv výkonu zobrazí.",
			"A képernyő sarka, ahol a teljesítmény-kijelző megjelenik.", "パフォーマンス表示を置く画面の隅です。",
			"성능 오버레이가 표시될 화면 모서리입니다.", "效能資訊疊加顯示在畫面的哪個角落。")
		.Add("REFII_SET_VALUE_TOP_LEFT", "Top Left", "En haut à gauche", "Oben links", "In alto a sinistra",
			"Arriba a la izquierda", "Слева сверху", "Lewy górny", "Vlevo nahoře", "Bal felső", "左上", "왼쪽 위", "左上")
		.Add("REFII_SET_VALUE_TOP_RIGHT", "Top Right", "En haut à droite", "Oben rechts", "In alto a destra",
			"Arriba a la derecha", "Справа сверху", "Prawy górny", "Vpravo nahoře", "Jobb felső", "右上", "오른쪽 위", "右上")
		.Add("REFII_SET_VALUE_BOTTOM_LEFT", "Bottom Left", "En bas à gauche", "Unten links", "In basso a sinistra",
			"Abajo a la izquierda", "Слева снизу", "Lewy dolny", "Vlevo dole", "Bal alsó", "左下", "왼쪽 아래", "左下")
		.Add("REFII_SET_VALUE_BOTTOM_RIGHT", "Bottom Right", "En bas à droite", "Unten rechts", "In basso a destra",
			"Abajo a la derecha", "Справа снизу", "Prawy dolny", "Vpravo dole", "Jobb alsó", "右下", "오른쪽 아래", "右下")
		// 9B-1b AAA-26: cost badges and the video memory line.
		.Add("REFII_SET_COST", "Cost: processor {0}, graphics card {1}, video memory {2}.",
			"Coût : processeur {0}, carte graphique {1}, mémoire vidéo {2}.",
			"Kosten: Prozessor {0}, Grafikkarte {1}, Videospeicher {2}.",
			"Costo: processore {0}, scheda video {1}, memoria video {2}.",
			"Coste: procesador {0}, tarjeta gráfica {1}, memoria de vídeo {2}.",
			"Нагрузка: процессор — {0}, видеокарта — {1}, видеопамять — {2}.",
			"Koszt: procesor {0}, karta graficzna {1}, pamięć wideo {2}.",
			"Náročnost: procesor {0}, grafická karta {1}, videopaměť {2}.",
			"Terhelés: processzor {0}, videokártya {1}, videomemória {2}.",
			"負荷：CPU {0}、GPU {1}、ビデオメモリ {2}", "부하: CPU {0}, 그래픽 카드 {1}, 비디오 메모리 {2}",
			"負載：處理器 {0}、顯示卡 {1}、顯示記憶體 {2}")
		.Add("REFII_SET_COST_NONE", "none", "nul", "keine", "nessuno", "nulo", "нет", "brak", "žádná", "nincs", "なし",
			"없음", "無")
		.Add("REFII_SET_COST_LOW", "low", "faible", "gering", "basso", "bajo", "низкая", "niski", "nízká", "alacsony",
			"低", "낮음", "低")
		.Add("REFII_SET_COST_MEDIUM", "medium", "moyen", "mittel", "medio", "medio", "средняя", "średni", "střední",
			"közepes", "中", "중간", "中")
		.Add("REFII_SET_COST_HIGH", "high", "élevé", "hoch", "alto", "alto", "высокая", "wysoki", "vysoká", "magas",
			"高", "높음", "高")
		.Add("REFII_SET_VRAM", "Video memory: about {0} GB of {1} GB.", "Mémoire vidéo : environ {0} Go sur {1} Go.",
			"Videospeicher: etwa {0} GB von {1} GB.", "Memoria video: circa {0} GB su {1} GB.",
			"Memoria de vídeo: unos {0} GB de {1} GB.", "Видеопамять: около {0} ГБ из {1} ГБ.",
			"Pamięć wideo: około {0} GB z {1} GB.", "Videopaměť: asi {0} GB z {1} GB.",
			"Videomemória: kb. {0} GB / {1} GB.", "ビデオメモリ：約 {0} GB / {1} GB", "비디오 메모리: 약 {0}GB / {1}GB",
			"顯示記憶體：約 {0} GB / {1} GB")
		.Add("REFII_SET_VRAM_ESTIMATE", "Video memory: about {0} GB.", "Mémoire vidéo : environ {0} Go.",
			"Videospeicher: etwa {0} GB.", "Memoria video: circa {0} GB.", "Memoria de vídeo: unos {0} GB.",
			"Видеопамять: около {0} ГБ.", "Pamięć wideo: około {0} GB.", "Videopaměť: asi {0} GB.",
			"Videomemória: kb. {0} GB.", "ビデオメモリ：約 {0} GB", "비디오 메모리: 약 {0}GB", "顯示記憶體：約 {0} GB")
		.Add("REFII_SET_VRAM_TIGHT", "Tight: may stutter in busy places.",
			"Juste : risque de saccades dans les zones chargées.", "Knapp: In belebten Gegenden kann es ruckeln.",
			"Al limite: possibili scatti nelle zone affollate.", "Justo: puede haber tirones en zonas concurridas.",
			"На пределе: возможны подтормаживания в людных местах.",
			"Na granicy: możliwe przycięcia w zatłoczonych miejscach.", "Na hraně: v rušných místech může hra trhat.",
			"Szűkös: zsúfolt helyeken akadozhat.", "余裕なし：混雑した場所でカクつく場合があります。",
			"빠듯함: 붐비는 곳에서 끊김이 생길 수 있습니다.", "吃緊：在熱鬧場景可能會卡頓。")
		.Add("REFII_SET_VRAM_OVER", "Over: expect stutter.", "Dépassement : attendez-vous à des saccades.",
			"Überschritten: Ruckler sind zu erwarten.", "Oltre il limite: aspettati scatti.", "Excedido: habrá tirones.",
			"Превышено: будут подтормаживания.", "Przekroczono: spodziewaj się przycięć.",
			"Překročeno: počítejte s trháním.", "Túllépve: akadozásra számíts.", "超過：カクつきが発生します。",
			"초과: 끊김이 발생합니다.", "超出：會出現卡頓。")
		// 9B-1b AAA-14: the HDR calibration page.
		.Add("REFII_HDR_CAL", "HDR Calibration", "Calibrage HDR", "HDR-Kalibrierung", "Calibrazione HDR",
			"Calibración HDR", "Калибровка HDR", "Kalibracja HDR", "Kalibrace HDR", "HDR-kalibráció",
			"HDRキャリブレーション", "HDR 보정", "HDR 校準")
		.Add("REFII_HDR_CAL_PEAK", "Peak Brightness", "Luminosité maximale", "Spitzenhelligkeit",
			"Luminosità di picco", "Brillo máximo", "Пиковая яркость", "Jasność szczytowa", "Špičkový jas",
			"Csúcsfényerő", "最大輝度", "최대 밝기", "峰值亮度")
		.Add("REFII_HDR_CAL_PEAK_DESC",
			"Raise this until the sun in the bright square just disappears, then step back one.",
			"Augmentez jusqu'à ce que le soleil du carré lumineux disparaisse tout juste, puis revenez d'un cran.",
			"Erhöhe den Wert, bis die Sonne im hellen Quadrat gerade verschwindet, und gehe dann eine Stufe zurück.",
			"Aumenta finché il sole nel quadrato luminoso non scompare appena, poi torna indietro di un passo.",
			"Súbelo hasta que el sol del cuadrado brillante desaparezca justo, y baja un paso.",
			"Увеличивайте, пока солнце в ярком квадрате не исчезнет, затем вернитесь на шаг назад.",
			"Zwiększaj, aż słońce w jasnym kwadracie ledwo zniknie, a potem cofnij o jeden krok.",
			"Zvyšujte, dokud slunce v jasném čtverci právě nezmizí, pak se vraťte o krok zpět.",
			"Növeld, amíg a nap a világos négyzetben épp eltűnik, majd lépj vissza egyet.",
			"明るい四角の中の太陽がちょうど見えなくなるまで上げ、そこから1段階戻してください。",
			"밝은 사각형 안의 태양이 막 사라질 때까지 올린 다음 한 단계 내리세요.",
			"調高至亮方塊中的太陽剛好消失，再調回一格。")
		.Add("REFII_HDR_CAL_PAPER", "Paper White", "Blanc papier", "Papierweiß", "Bianco carta", "Blanco papel",
			"Белый лист", "Biel papieru", "Bílá papíru", "Papírfehér", "ペーパーホワイト", "종이 흰색", "紙白")
		.Add("REFII_HDR_CAL_PAPER_DESC",
			"How bright white is: the menus and the white square. Pick what is comfortable in your room. Then set your TV's brightness so the second dark square is barely visible.",
			"La luminosité du blanc : les menus et le carré blanc. Choisissez ce qui est confortable dans votre pièce. Réglez ensuite la luminosité de votre téléviseur pour que le deuxième carré sombre soit à peine visible.",
			"Wie hell Weiß ist: die Menüs und das weiße Quadrat. Wähle, was in deinem Raum angenehm ist. Stelle dann die Helligkeit deines Fernsehers so ein, dass das zweite dunkle Quadrat gerade noch sichtbar ist.",
			"Quanto è luminoso il bianco: i menu e il quadrato bianco. Scegli ciò che è comodo nella tua stanza. Poi regola la luminosità del televisore finché il secondo quadrato scuro è appena visibile.",
			"El brillo del blanco: los menús y el cuadrado blanco. Elige lo que resulte cómodo en tu habitación. Después ajusta el brillo del televisor para que el segundo cuadrado oscuro apenas se vea.",
			"Яркость белого: меню и белый квадрат. Выберите комфортное значение для вашей комнаты. Затем настройте яркость телевизора так, чтобы второй тёмный квадрат был едва виден.",
			"Jasność bieli: menu i biały kwadrat. Wybierz wartość wygodną w twoim pokoju. Następnie ustaw jasność telewizora tak, aby drugi ciemny kwadrat był ledwo widoczny.",
			"Jak jasná je bílá: nabídky a bílý čtverec. Zvolte, co je ve vaší místnosti příjemné. Pak nastavte jas televizoru tak, aby byl druhý tmavý čtverec sotva viditelný.",
			"Milyen világos a fehér: a menük és a fehér négyzet. Válaszd azt, ami a szobádban kellemes. Ezután állítsd a tévé fényerejét úgy, hogy a második sötét négyzet épp csak látszódjon.",
			"白の明るさです（メニューと白い四角）。部屋で見やすい値を選んでください。次に、2番目の暗い四角がかろうじて見えるようにテレビの明るさを調整してください。",
			"흰색의 밝기입니다(메뉴와 흰색 사각형). 방에서 편안한 값을 고르세요. 그런 다음 두 번째 어두운 사각형이 겨우 보이도록 TV 밝기를 조정하세요.",
			"白色的亮度（選單與白色方塊）。請選擇在你房間中看起來舒適的數值。接著調整電視亮度，讓第二個暗方塊勉強可見。")
		.Add("REFII_HDR_CAL_OFF", "HDR output is off. Turn it on in Graphics first.",
			"La sortie HDR est désactivée. Activez-la d'abord dans Graphismes.",
			"Die HDR-Ausgabe ist aus. Schalte sie zuerst unter Grafik ein.",
			"L'uscita HDR è disattivata. Attivala prima in Grafica.",
			"La salida HDR está desactivada. Actívala primero en Gráficos.",
			"Вывод HDR выключен. Сначала включите его в разделе «Графика».",
			"Wyjście HDR jest wyłączone. Najpierw włącz je w sekcji Grafika.",
			"Výstup HDR je vypnutý. Nejprve jej zapněte v nabídce Grafika.",
			"A HDR-kimenet ki van kapcsolva. Előbb kapcsold be a Grafika menüben.",
			"HDR出力がオフです。先に「グラフィック」でオンにしてください。", "HDR 출력이 꺼져 있습니다. 먼저 그래픽에서 켜세요.",
			"HDR 輸出已關閉。請先在「圖形」中開啟。")
		.Add("REFII_SET_NITS", "{0} nits", "{0} nits", "{0} Nits", "{0} nit", "{0} nits", "{0} нит", "{0} nitów",
			"{0} nitů", "{0} nit", "{0} nit", "{0}니트", "{0} 尼特");
}
