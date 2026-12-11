namespace Refii.Text;

/// <summary>
/// THE AUDIO OUTPUT PAGE'S WORDS (9B-3 AAA-31, AAA-17): the in-game Audio Output page's title, row names,
/// explanations and value words, in every culture <see cref="Cultures"/> states. Shared by every title;
/// added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The Audio Output page's words, added to <paramref name="table"/>.</summary>
	private static Table WithAudioWords(Table table) => table
		.Add("REFII_AUDIO_OUTPUT", "Audio Output", "Sortie audio", "Audioausgabe", "Uscita audio", "Salida de audio",
			"Аудиовыход", "Wyjście audio", "Zvukový výstup", "Hangkimenet", "オーディオ出力", "오디오 출력", "音訊輸出")

		.Add("REFII_SET_AUDIO_OUTPUT_DEVICE", "Output Device", "Périphérique de sortie", "Ausgabegerät",
			"Dispositivo di uscita", "Dispositivo de salida", "Устройство вывода", "Urządzenie wyjściowe",
			"Výstupní zařízení", "Kimeneti eszköz", "出力デバイス", "출력 장치", "輸出裝置")
		.Add("REFII_SET_AUDIO_OUTPUT_DEVICE_DESC",
			"The speakers or headphones to play through. If the chosen device is unplugged, the game uses the system's default until it returns.",
			"Les haut-parleurs ou le casque utilisés. Si le périphérique choisi est débranché, le jeu utilise celui du système jusqu'à son retour.",
			"Die Lautsprecher oder Kopfhörer für die Wiedergabe. Wird das gewählte Gerät getrennt, nutzt das Spiel bis zur Rückkehr das Standardgerät des Systems.",
			"Gli altoparlanti o le cuffie da usare. Se il dispositivo scelto viene scollegato, il gioco usa quello predefinito del sistema finché non torna.",
			"Los altavoces o auriculares que se usan. Si el dispositivo elegido se desconecta, el juego usa el predeterminado del sistema hasta que vuelva.",
			"Колонки или наушники для звука. Если выбранное устройство отключено, игра использует системное по умолчанию, пока оно не вернётся.",
			"Głośniki lub słuchawki do odtwarzania. Gdy wybrane urządzenie zostanie odłączone, gra używa domyślnego urządzenia systemu, dopóki nie wróci.",
			"Reproduktory nebo sluchátka pro přehrávání. Když je zvolené zařízení odpojeno, hra použije výchozí zařízení systému, dokud se nevrátí.",
			"A lejátszáshoz használt hangszórók vagy fejhallgató. Ha a kiválasztott eszközt leválasztják, a játék a rendszer alapértelmezettjét használja, amíg vissza nem tér.",
			"再生に使うスピーカーまたはヘッドホンです。選んだデバイスが外れると、戻るまでシステムの既定のデバイスを使います。",
			"재생에 사용할 스피커나 헤드폰입니다. 선택한 장치가 분리되면 다시 연결될 때까지 시스템 기본 장치를 사용합니다.",
			"用來播放的喇叭或耳機。選擇的裝置拔除時，遊戲會改用系統預設裝置，直到它重新連接。")
		.Add("REFII_SET_AUDIO_OUTPUT_DEVICE_DEFAULT", "System Default", "Par défaut du système", "Systemstandard",
			"Predefinito di sistema", "Predeterminado del sistema", "Системное по умолчанию", "Domyślne systemowe",
			"Výchozí systému", "Rendszer alapértelmezett", "システムの既定", "시스템 기본값", "系統預設")

		.Add("REFII_SET_MASTER_VOLUME", "Master Volume", "Volume principal", "Gesamtlautstärke", "Volume generale",
			"Volumen general", "Общая громкость", "Głośność główna", "Celková hlasitost", "Fő hangerő", "マスター音量",
			"마스터 볼륨", "主音量")
		.Add("REFII_SET_MASTER_VOLUME_DESC",
			"Every sound together, on top of the game's own music, effects and speech volumes.",
			"Tous les sons ensemble, en plus des volumes de musique, d'effets et de voix du jeu.",
			"Alle Klänge zusammen, zusätzlich zu den Lautstärken für Musik, Effekte und Sprache im Spiel.",
			"Tutti i suoni insieme, oltre ai volumi di musica, effetti e voci del gioco.",
			"Todos los sonidos juntos, además de los volúmenes de música, efectos y voces del juego.",
			"Все звуки вместе, поверх собственных настроек громкости музыки, эффектов и речи в игре.",
			"Wszystkie dźwięki razem, oprócz głośności muzyki, efektów i mowy w samej grze.",
			"Všechny zvuky dohromady, nad vlastní hlasitostí hudby, efektů a řeči ve hře.",
			"Az összes hang együtt, a játék saját zene-, effekt- és beszédhangereje felett.",
			"すべての音をまとめた音量です。ゲーム内の音楽・効果音・音声の音量に加えて働きます。",
			"모든 소리를 합친 음량입니다. 게임 자체의 음악, 효과음, 음성 음량 위에 적용됩니다.",
			"所有聲音的整體音量，疊加在遊戲本身的音樂、音效與語音音量之上。")

		.Add("REFII_SET_AUDIO_MUTE", "Mute", "Couper le son", "Stummschalten", "Disattiva audio", "Silenciar",
			"Без звука", "Wycisz", "Ztlumit", "Némítás", "ミュート", "음소거", "靜音")
		.Add("REFII_SET_AUDIO_MUTE_DESC", "Silences the game.", "Coupe le son du jeu.", "Schaltet das Spiel stumm.",
			"Silenzia il gioco.", "Silencia el juego.", "Отключает звук игры.", "Wycisza grę.", "Ztlumí hru.",
			"Elnémítja a játékot.", "ゲームの音を消します。", "게임 소리를 끕니다.", "將遊戲靜音。")

		.Add("REFII_SET_MUTE_UNFOCUSED", "Mute in Background", "Couper le son en arrière-plan",
			"Im Hintergrund stummschalten", "Silenzia in background", "Silenciar en segundo plano",
			"Без звука в фоне", "Wycisz w tle", "Ztlumit na pozadí", "Némítás a háttérben", "バックグラウンドでミュート",
			"백그라운드에서 음소거", "背景執行時靜音")
		.Add("REFII_SET_MUTE_UNFOCUSED_DESC",
			"Silences the game while you are in another window.",
			"Coupe le son du jeu lorsque vous êtes dans une autre fenêtre.",
			"Schaltet das Spiel stumm, solange du in einem anderen Fenster bist.",
			"Silenzia il gioco mentre sei in un'altra finestra.",
			"Silencia el juego mientras estás en otra ventana.",
			"Отключает звук игры, пока вы в другом окне.",
			"Wycisza grę, gdy jesteś w innym oknie.",
			"Ztlumí hru, když jste v jiném okně.",
			"Elnémítja a játékot, amíg egy másik ablakban vagy.",
			"別のウィンドウを使っている間、ゲームの音を消します。",
			"다른 창을 사용하는 동안 게임 소리를 끕니다.",
			"你在其他視窗時將遊戲靜音。")

		.Add("REFII_SET_AUDIO_DYNAMIC_RANGE", "Dynamic Range", "Plage dynamique", "Dynamikumfang", "Gamma dinamica",
			"Rango dinámico", "Динамический диапазон", "Zakres dynamiki", "Dynamický rozsah", "Dinamikatartomány",
			"ダイナミックレンジ", "다이내믹 레인지", "動態範圍")
		.Add("REFII_SET_AUDIO_DYNAMIC_RANGE_DESC",
			"How far apart quiet and loud sounds are. Night mode keeps speech clear and explosions down for playing quietly.",
			"L'écart entre les sons faibles et forts. Le mode nuit garde les voix claires et atténue les explosions pour jouer discrètement.",
			"Wie weit leise und laute Klänge auseinanderliegen. Der Nachtmodus hält Sprache klar und Explosionen leise, um leise zu spielen.",
			"Quanto distano i suoni deboli da quelli forti. La modalità notte mantiene chiare le voci e attenua le esplosioni per giocare a basso volume.",
			"Cuánta diferencia hay entre los sonidos suaves y los fuertes. El modo nocturno mantiene clara la voz y baja las explosiones para jugar en silencio.",
			"Насколько различаются тихие и громкие звуки. Ночной режим сохраняет речь разборчивой и приглушает взрывы для тихой игры.",
			"Jak duża jest różnica między cichymi a głośnymi dźwiękami. Tryb nocny utrzymuje wyraźną mowę i ścisza wybuchy, by grać cicho.",
			"Jak daleko od sebe jsou tiché a hlasité zvuky. Noční režim drží řeč srozumitelnou a výbuchy tišší pro tiché hraní.",
			"Mekkora a különbség a halk és a hangos hangok között. Az éjszakai mód érthetően tartja a beszédet és tompítja a robbanásokat a halk játékhoz.",
			"小さな音と大きな音の差です。夜間モードは静かに遊べるよう、声をはっきり保ち爆発音を抑えます。",
			"작은 소리와 큰 소리의 차이입니다. 야간 모드는 조용히 플레이하도록 대사를 또렷하게 하고 폭발음을 줄입니다.",
			"安靜與大聲聲音之間的差距。夜間模式會讓語音清晰並壓低爆炸聲，適合小聲遊玩。")
		.Add("REFII_SET_AUDIO_DYNAMIC_RANGE_HOME_THEATER", "Home Theatre", "Home cinéma", "Heimkino", "Home theater",
			"Cine en casa", "Домашний кинотеатр", "Kino domowe", "Domácí kino", "Házimozi", "ホームシアター", "홈 시어터",
			"家庭劇院")
		.Add("REFII_SET_AUDIO_DYNAMIC_RANGE_HEADPHONES", "Headphones", "Casque", "Kopfhörer", "Cuffie", "Auriculares",
			"Наушники", "Słuchawki", "Sluchátka", "Fejhallgató", "ヘッドホン", "헤드폰", "耳機")
		.Add("REFII_SET_AUDIO_DYNAMIC_RANGE_NIGHT", "Night Mode", "Mode nuit", "Nachtmodus", "Modalità notte",
			"Modo nocturno", "Ночной режим", "Tryb nocny", "Noční režim", "Éjszakai mód", "夜間モード", "야간 모드", "夜間模式")

		.Add("REFII_SET_AUDIO_MONO", "Mono Audio", "Son mono", "Mono-Audio", "Audio mono", "Audio mono", "Моно-звук",
			"Dźwięk mono", "Mono zvuk", "Monó hang", "モノラル音声", "모노 오디오", "單聲道音訊")
		.Add("REFII_SET_AUDIO_MONO_DESC",
			"Plays both channels in both ears, for one-sided hearing or a single earbud.",
			"Diffuse les deux canaux dans les deux oreilles, pour une audition d'un seul côté ou un seul écouteur.",
			"Gibt beide Kanäle auf beiden Ohren wieder, bei einseitigem Hören oder mit nur einem Ohrhörer.",
			"Riproduce entrambi i canali in entrambe le orecchie, per chi sente da un lato solo o usa un solo auricolare.",
			"Reproduce ambos canales en los dos oídos, para quien oye por un solo lado o usa un solo auricular.",
			"Воспроизводит оба канала в обоих ушах — при одностороннем слухе или с одним наушником.",
			"Odtwarza oba kanały w obu uszach, przy słyszeniu jednostronnym lub z jedną słuchawką.",
			"Přehrává oba kanály do obou uší, pro jednostranný sluch nebo jedno sluchátko.",
			"Mindkét csatornát mindkét fülbe játssza, egyoldali halláshoz vagy egyetlen fülhallgatóhoz.",
			"左右のチャンネルを両耳で再生します。片耳の聴こえや片耳イヤホンに。",
			"양쪽 채널을 두 귀 모두에 재생합니다. 한쪽 청력이나 이어폰 한쪽만 쓸 때 유용합니다.",
			"在兩耳播放兩個聲道，適合單側聽力或只用一邊耳機。");
}
