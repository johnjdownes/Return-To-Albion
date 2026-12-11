namespace Refii.Text;

/// <summary>
/// THE CONTROLLER PAGE'S WORDS (9B-2b AAA-16, AAA-34): the in-game Controller page's title, row names,
/// explanations and value words, in every culture <see cref="Cultures"/> states. Shared by every title;
/// added to <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The Controller page's words, added to <paramref name="table"/>.</summary>
	private static Table WithControllerWords(Table table) => table
		.Add("REFII_CONTROLLER", "Controller", "Manette", "Controller", "Controller", "Mando", "Геймпад", "Kontroler",
			"Ovladač", "Kontroller", "コントローラー", "컨트롤러", "控制器")

		.Add("REFII_SET_VIBRATION_STRENGTH", "Vibration Strength", "Intensité des vibrations", "Vibrationsstärke",
			"Intensità della vibrazione", "Intensidad de la vibración", "Сила вибрации", "Siła wibracji",
			"Síla vibrací", "Rezgés erőssége", "振動の強さ", "진동 세기", "震動強度")
		.Add("REFII_SET_VIBRATION_STRENGTH_DESC",
			"How strongly the controller vibrates. 0% turns vibration off; above 100% makes it stronger than the original.",
			"L'intensité des vibrations de la manette. 0 % les désactive ; au-delà de 100 %, elles sont plus fortes que l'original.",
			"Wie stark der Controller vibriert. 0 % schaltet die Vibration aus; über 100 % ist sie stärker als im Original.",
			"Quanto vibra il controller. 0% disattiva la vibrazione; oltre il 100% è più forte dell'originale.",
			"La fuerza con la que vibra el mando. 0 % desactiva la vibración; por encima del 100 % es más fuerte que la original.",
			"Насколько сильно вибрирует геймпад. 0% отключает вибрацию; выше 100% — сильнее, чем в оригинале.",
			"Jak mocno wibruje kontroler. 0% wyłącza wibracje; powyżej 100% są silniejsze niż w oryginale.",
			"Jak silně ovladač vibruje. 0 % vibrace vypne; nad 100 % jsou silnější než v originále.",
			"Milyen erősen rezeg a kontroller. A 0% kikapcsolja a rezgést; 100% felett erősebb az eredetinél.",
			"コントローラーの振動の強さです。0%で振動がオフになり、100%を超えると元より強くなります。",
			"컨트롤러가 진동하는 세기입니다. 0%는 진동을 끄고, 100%를 넘으면 원래보다 강해집니다.",
			"控制器的震動強度。0% 會關閉震動；超過 100% 會比原版更強。")

		.Add("REFII_SET_GYRO_AIM_MODE", "Gyro Aiming", "Visée gyroscopique", "Gyro-Zielen", "Mira giroscopica",
			"Apuntado giroscópico", "Гироприцеливание", "Celowanie żyroskopem", "Míření gyroskopem",
			"Giroszkópos célzás", "ジャイロエイム", "자이로 조준", "陀螺儀瞄準")
		.Add("REFII_SET_GYRO_AIM_MODE_DESC",
			"Turns the camera by tilting a controller with motion sensors. While aiming uses it only when you aim.",
			"Tourne la caméra en inclinant une manette dotée de capteurs de mouvement. « Pendant la visée » ne l'utilise que lorsque vous visez.",
			"Dreht die Kamera durch Neigen eines Controllers mit Bewegungssensoren. „Beim Zielen“ nutzt sie nur, während du zielst.",
			"Ruota la telecamera inclinando un controller con sensori di movimento. «Durante la mira» la usa solo quando miri.",
			"Gira la cámara al inclinar un mando con sensores de movimiento. «Al apuntar» solo la usa cuando apuntas.",
			"Поворачивает камеру наклоном геймпада с датчиками движения. «При прицеливании» — только когда вы целитесь.",
			"Obraca kamerę przez przechylanie kontrolera z czujnikami ruchu. „Podczas celowania” działa tylko, gdy celujesz.",
			"Otáčí kamerou nakláněním ovladače s pohybovými senzory. „Při míření“ ji používá jen při míření.",
			"A kamerát mozgásérzékelős kontroller döntésével forgatja. A „Célzás közben” csak célzáskor használja.",
			"モーションセンサー付きのコントローラーを傾けてカメラを回します。「狙っている間」は狙っているときだけ使います。",
			"모션 센서가 있는 컨트롤러를 기울여 카메라를 돌립니다. '조준 중'은 조준할 때만 사용합니다.",
			"傾斜具有動作感應器的控制器來轉動鏡頭。「瞄準時」只在瞄準時使用。")
		.Add("REFII_SET_GYRO_AIM_MODE_AIM", "While Aiming", "Pendant la visée", "Beim Zielen", "Durante la mira",
			"Al apuntar", "При прицеливании", "Podczas celowania", "Při míření", "Célzás közben", "狙っている間",
			"조준 중", "瞄準時")
		.Add("REFII_SET_GYRO_AIM_MODE_ALWAYS", "Always", "Toujours", "Immer", "Sempre", "Siempre", "Всегда", "Zawsze",
			"Vždy", "Mindig", "常に", "항상", "總是")
		.Add("REFII_SET_GYRO_SENSITIVITY", "Gyro Sensitivity", "Sensibilité du gyroscope", "Gyro-Empfindlichkeit",
			"Sensibilità giroscopio", "Sensibilidad del giroscopio", "Чувствительность гироскопа",
			"Czułość żyroskopu", "Citlivost gyroskopu", "Giroszkóp érzékenysége", "ジャイロ感度", "자이로 감도",
			"陀螺儀靈敏度")
		.Add("REFII_SET_GYRO_SENSITIVITY_DESC",
			"How far the camera turns for each degree you tilt the controller.",
			"De combien la caméra tourne pour chaque degré d'inclinaison de la manette.",
			"Wie weit sich die Kamera pro Grad Neigung des Controllers dreht.",
			"Di quanto ruota la telecamera per ogni grado di inclinazione del controller.",
			"Cuánto gira la cámara por cada grado que inclinas el mando.",
			"Насколько поворачивается камера на каждый градус наклона геймпада.",
			"O ile obraca się kamera na każdy stopień przechylenia kontrolera.",
			"O kolik se kamera otočí za každý stupeň naklonění ovladače.",
			"Mennyit fordul a kamera a kontroller minden egyes fokos döntésére.",
			"コントローラーを1度傾けるごとにカメラが回る量です。",
			"컨트롤러를 1도 기울일 때마다 카메라가 도는 정도입니다.",
			"控制器每傾斜一度時鏡頭轉動的幅度。")

		.Add("REFII_SET_DUALSENSE_LIGHTBAR", "Controller Light", "Lumière de la manette", "Controller-Licht",
			"Luce del controller", "Luz del mando", "Подсветка геймпада", "Podświetlenie kontrolera",
			"Světlo ovladače", "Kontroller fénye", "コントローラーのライト", "컨트롤러 조명", "控制器燈光")
		.Add("REFII_SET_DUALSENSE_LIGHTBAR_DESC",
			"On controllers with a light bar, colours it by your hero's health or morality.",
			"Sur les manettes équipées d'une barre lumineuse, la colore selon la santé ou la moralité de votre héros.",
			"Färbt bei Controllern mit Lichtleiste diese nach der Gesundheit oder Moral deines Helden.",
			"Sui controller con barra luminosa, la colora in base alla salute o alla moralità del tuo eroe.",
			"En los mandos con barra de luz, la colorea según la salud o la moralidad de tu héroe.",
			"На геймпадах со световой панелью окрашивает её по здоровью или морали героя.",
			"Na kontrolerach z paskiem świetlnym barwi go według zdrowia lub moralności bohatera.",
			"Na ovladačích se světelnou lištou ji obarví podle zdraví nebo morálky hrdiny.",
			"A fénycsíkkal rendelkező kontrollereken a hősöd életereje vagy erkölcse szerint színezi.",
			"ライトバーのあるコントローラーで、ヒーローの体力または善悪に合わせて色を付けます。",
			"라이트 바가 있는 컨트롤러에서 영웅의 체력이나 성향에 따라 색을 바꿉니다.",
			"在有燈條的控制器上，依英雄的生命值或道德值變換顏色。")
		.Add("REFII_SET_DUALSENSE_LIGHTBAR_HEALTH", "Health", "Santé", "Gesundheit", "Salute", "Salud", "Здоровье",
			"Zdrowie", "Zdraví", "Életerő", "体力", "체력", "生命值")
		.Add("REFII_SET_DUALSENSE_LIGHTBAR_MORALITY", "Morality", "Moralité", "Moral", "Moralità", "Moralidad",
			"Мораль", "Moralność", "Morálka", "Erkölcs", "善悪", "성향", "道德值")

		.Add("REFII_SET_STICK_SWAP_SOUTHPAW", "Southpaw Sticks", "Sticks inversés (gaucher)",
			"Sticks tauschen (Linkshänder)", "Levette invertite (mancini)", "Sticks invertidos (zurdos)",
			"Смена стиков (для левшей)", "Zamiana gałek (leworęczni)", "Prohození páček (leváci)",
			"Karok cseréje (balkezes)", "スティック入れ替え（サウスポー）", "스틱 교체(왼손잡이)", "左右類比搖桿互換")
		.Add("REFII_SET_STICK_SWAP_SOUTHPAW_DESC",
			"Swaps the left and right sticks: the right stick moves your hero and the left stick turns the camera.",
			"Inverse les sticks gauche et droit : le stick droit déplace votre héros et le gauche tourne la caméra.",
			"Tauscht linken und rechten Stick: Der rechte Stick bewegt deinen Helden, der linke dreht die Kamera.",
			"Scambia le levette sinistra e destra: la destra muove l'eroe e la sinistra ruota la telecamera.",
			"Intercambia los sticks izquierdo y derecho: el derecho mueve a tu héroe y el izquierdo gira la cámara.",
			"Меняет местами левый и правый стики: правый двигает героя, левый поворачивает камеру.",
			"Zamienia lewą i prawą gałkę: prawa porusza bohaterem, a lewa obraca kamerę.",
			"Prohodí levou a pravou páčku: pravá pohybuje hrdinou a levá otáčí kamerou.",
			"Felcseréli a bal és jobb kart: a jobb mozgatja a hőst, a bal forgatja a kamerát.",
			"左右のスティックを入れ替えます。右スティックでヒーローを動かし、左スティックでカメラを回します。",
			"왼쪽과 오른쪽 스틱을 바꿉니다. 오른쪽 스틱으로 영웅을 움직이고 왼쪽 스틱으로 카메라를 돌립니다.",
			"互換左右類比搖桿：右搖桿移動英雄，左搖桿轉動鏡頭。")
		.Add("REFII_SET_NINTENDO_CONFIRM_SWAP", "Nintendo Confirm Swap", "Inversion confirmer (Nintendo)",
			"Bestätigen tauschen (Nintendo)", "Inverti conferma (Nintendo)", "Intercambiar confirmar (Nintendo)",
			"Смена подтверждения (Nintendo)", "Zamiana potwierdzenia (Nintendo)", "Prohození potvrzení (Nintendo)",
			"Megerősítés cseréje (Nintendo)", "決定ボタン入れ替え（Nintendo）", "확인 버튼 교체(Nintendo)",
			"確認鍵互換（Nintendo）")
		.Add("REFII_SET_NINTENDO_CONFIRM_SWAP_DESC",
			"On Nintendo controllers, swaps the A and B buttons so the right-hand button confirms. Button prompts follow.",
			"Sur les manettes Nintendo, inverse les boutons A et B pour que le bouton de droite confirme. Les icônes suivent.",
			"Tauscht bei Nintendo-Controllern A und B, sodass die rechte Taste bestätigt. Die Tastensymbole passen sich an.",
			"Sui controller Nintendo scambia i pulsanti A e B, così conferma il pulsante a destra. Le icone si adeguano.",
			"En los mandos de Nintendo, intercambia A y B para que el botón derecho confirme. Los iconos se adaptan.",
			"На геймпадах Nintendo меняет местами A и B, чтобы подтверждала правая кнопка. Подсказки меняются тоже.",
			"Na kontrolerach Nintendo zamienia przyciski A i B, aby prawy przycisk potwierdzał. Podpowiedzi też się zmieniają.",
			"Na ovladačích Nintendo prohodí tlačítka A a B, aby potvrzovalo pravé tlačítko. Ikony se přizpůsobí.",
			"Nintendo kontrollereken felcseréli az A és B gombot, így a jobb oldali gomb erősít meg. A gombjelek is követik.",
			"Nintendoのコントローラーで A と B を入れ替え、右側のボタンで決定します。ボタン表示も変わります。",
			"Nintendo 컨트롤러에서 A와 B 버튼을 바꿔 오른쪽 버튼으로 확인합니다. 버튼 표시도 바뀝니다.",
			"在 Nintendo 控制器上互換 A 與 B 鍵，改由右側按鍵確認。按鍵提示會一併變更。")
		.Add("REFII_SET_PAUSE_ON_PAD_DISCONNECT", "Pause When Controller Disconnects",
			"Pause à la déconnexion de la manette", "Pause bei getrenntem Controller",
			"Pausa alla disconnessione del controller", "Pausa al desconectar el mando",
			"Пауза при отключении геймпада", "Pauza po odłączeniu kontrolera", "Pozastavit při odpojení ovladače",
			"Szünet a kontroller leválasztásakor", "コントローラー切断時に一時停止", "컨트롤러 연결 끊김 시 일시 정지",
			"控制器中斷連線時暫停")
		.Add("REFII_SET_PAUSE_ON_PAD_DISCONNECT_DESC",
			"Opens the pause menu if player one's controller disconnects during play.",
			"Ouvre le menu pause si la manette du joueur 1 se déconnecte en cours de partie.",
			"Öffnet das Pausenmenü, wenn der Controller von Spieler 1 während des Spiels getrennt wird.",
			"Apre il menu di pausa se il controller del giocatore 1 si disconnette durante il gioco.",
			"Abre el menú de pausa si el mando del jugador 1 se desconecta durante la partida.",
			"Открывает меню паузы, если геймпад первого игрока отключается во время игры.",
			"Otwiera menu pauzy, gdy kontroler gracza 1 rozłączy się podczas gry.",
			"Otevře nabídku pozastavení, když se ovladač hráče 1 během hry odpojí.",
			"Megnyitja a szünetmenüt, ha az 1. játékos kontrollere játék közben leválik.",
			"プレイ中にプレイヤー1のコントローラーが切断されると、ポーズメニューを開きます。",
			"플레이 중 플레이어 1의 컨트롤러 연결이 끊기면 일시 정지 메뉴를 엽니다.",
			"遊戲中玩家 1 的控制器中斷連線時開啟暫停選單。")

		// The battery badge (AAA-37), a Display row.
		.Add("REFII_SET_HANDHELD_BATTERY_BADGE", "Battery Badge", "Indicateur de batterie", "Akkuanzeige",
			"Indicatore batteria", "Indicador de batería", "Индикатор батареи", "Wskaźnik baterii",
			"Ukazatel baterie", "Akkumulátorjelző", "バッテリー表示", "배터리 표시", "電量標示")
		.Add("REFII_SET_HANDHELD_BATTERY_BADGE_DESC",
			"Shows the battery's charge in the top right corner while playing, on handhelds and laptops.",
			"Affiche la charge de la batterie en haut à droite pendant la partie, sur les consoles portables et les ordinateurs portables.",
			"Zeigt während des Spiels oben rechts den Akkustand an, auf Handhelds und Laptops.",
			"Mostra la carica della batteria in alto a destra durante il gioco, su portatili e console portatili.",
			"Muestra la carga de la batería en la esquina superior derecha durante la partida, en portátiles y consolas portátiles.",
			"Показывает заряд батареи в правом верхнем углу во время игры на портативных консолях и ноутбуках.",
			"Pokazuje poziom baterii w prawym górnym rogu podczas gry, na konsolach przenośnych i laptopach.",
			"Během hraní ukazuje stav baterie v pravém horním rohu, na přenosných konzolích a noteboocích.",
			"Játék közben a jobb felső sarokban mutatja az akkumulátor töltöttségét kézikonzolokon és laptopokon.",
			"携帯型PCやノートPCで、プレイ中に右上にバッテリー残量を表示します。",
			"휴대용 기기와 노트북에서 플레이 중 오른쪽 위에 배터리 잔량을 표시합니다.",
			"在掌機和筆電上，遊戲時於右上角顯示電池電量。")
		.Add("REFII_BATTERY_PERCENT", "Battery {0}%", "Batterie {0} %", "Akku {0} %", "Batteria {0}%",
			"Batería {0} %", "Батарея {0}%", "Bateria {0}%", "Baterie {0} %", "Akkumulátor {0}%", "バッテリー {0}%",
			"배터리 {0}%", "電量 {0}%")
		.Add("REFII_BATTERY_CHARGING", "Charging {0}%", "En charge {0} %", "Lädt {0} %", "In carica {0}%",
			"Cargando {0} %", "Зарядка {0}%", "Ładowanie {0}%", "Nabíjení {0} %", "Töltés {0}%", "充電中 {0}%",
			"충전 중 {0}%", "充電中 {0}%");
}
