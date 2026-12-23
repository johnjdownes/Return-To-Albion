namespace Refii.Text;

/// <summary>
/// THE PERFORMANCE TOOLS' WORDS (9B-4): the start-up screen's steps, counts, time left and Skip
/// (AAA-07), the benchmark's Options row and its finished notice (AAA-15), and the dynamic-resolution
/// rows (AAA-29), in every culture <see cref="Cultures"/> states. Shared by every title; added to
/// <see cref="Shared"/> as it is built.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>The performance tools' words, added to <paramref name="table"/>.</summary>
	private static Table WithPerformanceWords(Table table) => table
		// AAA-07: the start-up screen.
		.Add("REFII_WARMUP_SHADERS", "Preparing shaders", "Préparation des shaders", "Shader werden vorbereitet",
			"Preparazione degli shader", "Preparando sombreadores", "Подготовка шейдеров", "Przygotowywanie shaderów",
			"Příprava shaderů", "Árnyalók előkészítése", "シェーダーを準備中", "셰이더 준비 중", "正在準備著色器")
		.Add("REFII_WARMUP_MATERIALS", "Preparing materials", "Préparation des matériaux", "Materialien werden vorbereitet",
			"Preparazione dei materiali", "Preparando materiales", "Подготовка материалов", "Przygotowywanie materiałów",
			"Příprava materiálů", "Anyagok előkészítése", "マテリアルを準備中", "재질 준비 중", "正在準備材質")
		.Add("REFII_WARMUP_TEXTURES", "Enhancing textures", "Amélioration des textures", "Texturen werden verbessert",
			"Miglioramento delle texture", "Mejorando texturas", "Улучшение текстур", "Ulepszanie tekstur",
			"Vylepšování textur", "Textúrák javítása", "テクスチャを強化中", "텍스처 개선 중", "正在強化材質貼圖")
		.Add("REFII_WARMUP_TERRAIN", "Preparing terrain", "Préparation du terrain", "Gelände wird vorbereitet",
			"Preparazione del terreno", "Preparando terreno", "Подготовка ландшафта", "Przygotowywanie terenu",
			"Příprava terénu", "Terep előkészítése", "地形を準備中", "지형 준비 중", "正在準備地形")
		.Add("REFII_WARMUP_PREPARING", "Preparing Albion...", "Préparation d'Albion...", "Albion wird vorbereitet...",
			"Preparazione di Albion...", "Preparando Albion...", "Подготовка Альбиона...", "Przygotowywanie Albionu...",
			"Příprava Albionu...", "Albion előkészítése...", "アルビオンを準備中...", "알비온 준비 중...", "正在準備阿爾比恩...")
		.Add("REFII_WARMUP_STEP", "step {0} of {1}", "étape {0} sur {1}", "Schritt {0} von {1}", "passo {0} di {1}",
			"paso {0} de {1}", "шаг {0} из {1}", "krok {0} z {1}", "krok {0} z {1}", "{0}/{1}. lépés", "ステップ {0}/{1}",
			"{1}단계 중 {0}단계", "第 {0} 步，共 {1} 步")
		.Add("REFII_WARMUP_COUNT", "{0} of {1}", "{0} sur {1}", "{0} von {1}", "{0} di {1}", "{0} de {1}", "{0} из {1}",
			"{0} z {1}", "{0} z {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}")
		.Add("REFII_WARMUP_TIME_LEFT", "about {0} left", "environ {0} restantes", "noch etwa {0}", "circa {0} rimanenti",
			"quedan unos {0}", "осталось около {0}", "pozostało około {0}", "zbývá asi {0}", "még kb. {0}",
			"残り約 {0}", "약 {0} 남음", "約剩 {0}")
		.Add("REFII_WARMUP_SKIP", "Skip (finish during play)", "Passer (terminer en jouant)",
			"Überspringen (im Spiel fertigstellen)", "Salta (completa durante il gioco)", "Omitir (terminar mientras juegas)",
			"Пропустить (завершить во время игры)", "Pomiń (dokończ podczas gry)", "Přeskočit (dokončit během hraní)",
			"Kihagyás (befejezés játék közben)", "スキップ（プレイ中に完了）", "건너뛰기 (플레이 중 완료)", "略過（在遊戲中完成）")
		.Add("REFII_WARMUP_SKIP_DESC",
			"Starts the game now. The rest is finished in the background, so some surfaces may sharpen a moment after they first appear.",
			"Lance le jeu maintenant. Le reste se termine en arrière-plan : certaines surfaces peuvent s'affiner un instant après leur apparition.",
			"Startet das Spiel sofort. Der Rest wird im Hintergrund fertiggestellt, daher können manche Oberflächen kurz nach dem Erscheinen schärfer werden.",
			"Avvia subito il gioco. Il resto viene completato in background, quindi alcune superfici possono diventare nitide un attimo dopo la comparsa.",
			"Inicia el juego ahora. El resto se termina en segundo plano, así que algunas superficies pueden nitidizarse un momento después de aparecer.",
			"Запускает игру сразу. Остальное завершится в фоне, поэтому некоторые поверхности могут стать чётче через мгновение после появления.",
			"Uruchamia grę od razu. Reszta kończy się w tle, więc niektóre powierzchnie mogą wyostrzyć się chwilę po pojawieniu.",
			"Spustí hru hned. Zbytek se dokončí na pozadí, takže některé povrchy se mohou zaostřit chvíli po prvním zobrazení.",
			"Azonnal elindítja a játékot. A többi a háttérben készül el, így egyes felületek a megjelenésük után egy pillanattal élesedhetnek.",
			"今すぐゲームを始めます。残りはバックグラウンドで仕上げるため、一部の表面は表示された少し後に鮮明になることがあります。",
			"지금 게임을 시작합니다. 나머지는 백그라운드에서 마무리되므로 일부 표면이 처음 나타난 잠시 후에 선명해질 수 있습니다.",
			"立即開始遊戲。其餘工作會在背景完成，因此部分表面可能在出現片刻後才變清晰。")
		// AAA-15: the benchmark row and its notices.
		.Add("REFII_BENCHMARK", "Benchmark", "Banc d'essai", "Benchmark", "Benchmark", "Prueba de rendimiento",
			"Тест производительности", "Test wydajności", "Test výkonu", "Teljesítményteszt", "ベンチマーク", "벤치마크",
			"效能測試")
		.Add("REFII_BENCHMARK_RUN", "Run Benchmark", "Lancer le banc d'essai", "Benchmark starten", "Avvia benchmark",
			"Ejecutar prueba de rendimiento", "Запустить тест", "Uruchom test wydajności", "Spustit test výkonu",
			"Teljesítményteszt indítása", "ベンチマークを実行", "벤치마크 실행", "執行效能測試")
		.Add("REFII_BENCHMARK_RUN_DESC",
			"Flies the camera around the hero and out to the horizon for 45 seconds, measuring the frame rate. It starts a few seconds after you close the menu; stand outdoors. The report goes to the benchmarks folder.",
			"La caméra tourne autour du héros puis file vers l'horizon pendant 45 s en mesurant les images par seconde. Démarre peu après la fermeture du menu ; restez dehors. Rapport dans le dossier benchmarks.",
			"Die Kamera fliegt 45 Sekunden um den Helden und zum Horizont und misst die Bildrate. Start kurz nach dem Schließen des Menüs; bleib im Freien. Der Bericht landet im Ordner benchmarks.",
			"La telecamera gira intorno all'eroe e vola verso l'orizzonte per 45 secondi misurando i fotogrammi. Parte poco dopo la chiusura del menu; resta all'aperto. Rapporto nella cartella benchmarks.",
			"La cámara gira alrededor del héroe y vuela hacia el horizonte durante 45 s midiendo los fotogramas. Empieza poco después de cerrar el menú; quédate al aire libre. Informe en la carpeta benchmarks.",
			"Камера 45 секунд облетает героя и уходит к горизонту, измеряя частоту кадров. Начнётся через несколько секунд после закрытия меню; встаньте на открытом месте. Отчёт — в папке benchmarks.",
			"Kamera przez 45 sekund krąży wokół bohatera i leci ku horyzontowi, mierząc liczbę klatek. Start kilka sekund po zamknięciu menu; stań na zewnątrz. Raport trafia do folderu benchmarks.",
			"Kamera 45 sekund krouží kolem hrdiny a letí k obzoru a měří snímkovou frekvenci. Test začne několik sekund po zavření nabídky; stůj venku. Zpráva se uloží do složky benchmarks.",
			"A kamera 45 másodpercig körberepüli a hőst, majd a horizont felé indul, és méri a képkockasebességet. A menü bezárása után indul; állj a szabadba. A jelentés a benchmarks mappába kerül.",
			"カメラが45秒間ヒーローの周りを回り、地平線へ飛んでフレームレートを測ります。メニューを閉じて数秒後に始まります。屋外で実行してください。結果は benchmarks フォルダーに保存されます。",
			"카메라가 45초 동안 영웅 주위를 돌고 지평선 쪽으로 날아가며 프레임 속도를 측정합니다. 메뉴를 닫고 몇 초 뒤에 시작하니 야외에 서 계세요. 보고서는 benchmarks 폴더에 저장됩니다.",
			"鏡頭會在 45 秒內繞著英雄飛行並飛向地平線，同時測量影格率。關閉選單數秒後開始，請站在戶外。報告會儲存在 benchmarks 資料夾中。")
		.Add("REFII_BENCHMARK_START", "Start", "Démarrer", "Starten", "Avvia", "Iniciar", "Начать", "Start", "Spustit",
			"Indítás", "開始", "시작", "開始")
		.Add("REFII_BENCHMARK_ARMED", "Ready: close the menu", "Prêt : fermez le menu", "Bereit: Menü schließen",
			"Pronto: chiudi il menu", "Listo: cierra el menú", "Готово: закройте меню", "Gotowe: zamknij menu",
			"Připraveno: zavři nabídku", "Kész: zárd be a menüt", "準備完了：メニューを閉じてください", "준비됨: 메뉴를 닫으세요",
			"就緒：請關閉選單")
		.Add("REFII_BENCHMARK_RUNNING", "Running", "En cours", "Läuft", "In corso", "En curso", "Выполняется", "W toku",
			"Probíhá", "Fut", "実行中", "실행 중", "執行中")
		.Add("REFII_BENCHMARK_UNAVAILABLE", "Not available", "Indisponible", "Nicht verfügbar", "Non disponibile",
			"No disponible", "Недоступно", "Niedostępne", "Není k dispozici", "Nem érhető el", "利用できません", "사용할 수 없음",
			"無法使用")
		.Add("REFII_BENCHMARK_LAST", "Last run: {0} FPS average, {1} FPS 1% low",
			"Dernier test : {0} IPS en moyenne, {1} IPS pour le 1 % le plus bas",
			"Letzter Lauf: {0} FPS im Schnitt, {1} FPS 1-%-Tief", "Ultima prova: {0} FPS di media, {1} FPS all'1% più basso",
			"Última prueba: {0} FPS de media, {1} FPS en el 1 % más bajo", "Последний тест: в среднем {0} FPS, 1% минимум {1} FPS",
			"Ostatni test: średnio {0} FPS, 1% najniższych {1} FPS", "Poslední test: průměr {0} FPS, 1% minimum {1} FPS",
			"Utolsó futás: átlag {0} FPS, 1%-os mélypont {1} FPS", "前回：平均 {0} FPS、1% 最低 {1} FPS",
			"지난 실행: 평균 {0} FPS, 1% 최저 {1} FPS", "上次：平均 {0} FPS，1% 最低 {1} FPS")
		.Add("REFII_BENCHMARK_STARTED_TEXT", "The benchmark has started. Opening the menu stops it.",
			"Le banc d'essai a commencé. Ouvrir le menu l'arrête.", "Der Benchmark läuft. Öffnen des Menüs bricht ihn ab.",
			"Il benchmark è iniziato. Aprire il menu lo interrompe.", "La prueba ha empezado. Abrir el menú la detiene.",
			"Тест начался. Открытие меню прерывает его.", "Test się rozpoczął. Otwarcie menu go przerywa.",
			"Test začal. Otevření nabídky ho zastaví.", "A teszt elindult. A menü megnyitása leállítja.",
			"ベンチマークを開始しました。メニューを開くと中止します。", "벤치마크를 시작했습니다. 메뉴를 열면 중지됩니다.",
			"效能測試已開始。開啟選單會中止測試。")
		.Add("REFII_BENCHMARK_DONE_TEXT", "Finished: {0} FPS average, {1} FPS 1% low. The report is in the benchmarks folder.",
			"Terminé : {0} IPS en moyenne, {1} IPS pour le 1 % le plus bas. Le rapport est dans le dossier benchmarks.",
			"Fertig: {0} FPS im Schnitt, {1} FPS 1-%-Tief. Der Bericht liegt im Ordner benchmarks.",
			"Terminato: {0} FPS di media, {1} FPS all'1% più basso. Il rapporto è nella cartella benchmarks.",
			"Terminado: {0} FPS de media, {1} FPS en el 1 % más bajo. El informe está en la carpeta benchmarks.",
			"Готово: в среднем {0} FPS, 1% минимум {1} FPS. Отчёт в папке benchmarks.",
			"Gotowe: średnio {0} FPS, 1% najniższych {1} FPS. Raport jest w folderze benchmarks.",
			"Hotovo: průměr {0} FPS, 1% minimum {1} FPS. Zpráva je ve složce benchmarks.",
			"Kész: átlag {0} FPS, 1%-os mélypont {1} FPS. A jelentés a benchmarks mappában van.",
			"完了：平均 {0} FPS、1% 最低 {1} FPS。結果は benchmarks フォルダーにあります。",
			"완료: 평균 {0} FPS, 1% 최저 {1} FPS. 보고서는 benchmarks 폴더에 있습니다.",
			"完成：平均 {0} FPS，1% 最低 {1} FPS。報告位於 benchmarks 資料夾。")
		.Add("REFII_BENCHMARK_CANCELLED_TEXT", "The benchmark was stopped. No report was saved.",
			"Le banc d'essai a été arrêté. Aucun rapport n'a été enregistré.", "Der Benchmark wurde abgebrochen. Kein Bericht gespeichert.",
			"Il benchmark è stato interrotto. Nessun rapporto salvato.", "La prueba se detuvo. No se guardó ningún informe.",
			"Тест прерван. Отчёт не сохранён.", "Test został przerwany. Nie zapisano raportu.",
			"Test byl zastaven. Žádná zpráva nebyla uložena.", "A teszt leállt. Nem készült jelentés.",
			"ベンチマークを中止しました。結果は保存されていません。", "벤치마크가 중지되었습니다. 보고서는 저장되지 않았습니다.",
			"效能測試已中止，未儲存報告。")
		.Add("REFII_BENCHMARK_COMPARED_TEXT", "Finished. The comparison is in the benchmarks folder.",
			"Terminé. La comparaison est dans le dossier benchmarks.", "Fertig. Der Vergleich liegt im Ordner benchmarks.",
			"Terminato. Il confronto è nella cartella benchmarks.", "Terminado. La comparación está en la carpeta benchmarks.",
			"Готово. Сравнение в папке benchmarks.", "Gotowe. Porównanie jest w folderze benchmarks.",
			"Hotovo. Srovnání je ve složce benchmarks.", "Kész. Az összehasonlítás a benchmarks mappában van.",
			"完了しました。比較結果は benchmarks フォルダーにあります。", "완료했습니다. 비교 결과는 benchmarks 폴더에 있습니다.",
			"完成。比較結果位於 benchmarks 資料夾。")
		.Add("REFII_BENCHMARK_COMPARE_STOPPED_TEXT", "Stopped early. What was measured is in the benchmarks folder.",
			"Arrêté avant la fin. Les mesures faites sont dans le dossier benchmarks.",
			"Vorzeitig beendet. Das bisher Gemessene liegt im Ordner benchmarks.",
			"Interrotto prima della fine. Le misure fatte sono nella cartella benchmarks.",
			"Detenido antes de terminar. Lo medido está en la carpeta benchmarks.",
			"Прервано раньше времени. Измеренное сохранено в папке benchmarks.",
			"Przerwano przed końcem. Dotychczasowe pomiary są w folderze benchmarks.",
			"Předčasně ukončeno. Naměřené údaje jsou ve složce benchmarks.",
			"Idő előtt leállt. Az eddigi mérések a benchmarks mappában vannak.",
			"途中で終了しました。それまでの測定結果は benchmarks フォルダーにあります。",
			"도중에 중지했습니다. 측정한 결과는 benchmarks 폴더에 있습니다.", "提前中止。已測量的結果位於 benchmarks 資料夾。")
		.Add("REFII_BENCHMARK_COMPARE_NONE_TEXT", "Nothing to compare: ray tracing does not run here.",
			"Rien à comparer : le ray tracing ne fonctionne pas ici.", "Nichts zu vergleichen: Raytracing läuft hier nicht.",
			"Niente da confrontare: il ray tracing qui non funziona.", "Nada que comparar: el trazado de rayos no funciona aquí.",
			"Сравнивать нечего: трассировка лучей здесь не работает.", "Nie ma czego porównać: śledzenie promieni tu nie działa.",
			"Není co srovnávat: sledování paprsků zde neběží.", "Nincs mit összehasonlítani: a sugárkövetés itt nem működik.",
			"比較できません：ここではレイトレーシングが動作しません。", "비교할 수 없습니다: 여기서는 레이 트레이싱이 작동하지 않습니다.",
			"無可比較：光線追蹤在此無法運作。")
		// AAA-29: the dynamic-resolution rows on the Graphics page.
		.Add("REFII_SET_DRS_ENABLED", "Dynamic Resolution", "Résolution dynamique", "Dynamische Auflösung",
			"Risoluzione dinamica", "Resolución dinámica", "Динамическое разрешение", "Rozdzielczość dynamiczna",
			"Dynamické rozlišení", "Dinamikus felbontás", "動的解像度", "동적 해상도", "動態解析度")
		.Add("REFII_SET_DRS_ENABLED_DESC",
			"Lowers the 3D render scale step by step when the graphics card misses the target frame rate, and raises it when there is room. Replaces 3D Render Scale. MSAA is turned off while it is on.",
			"Abaisse peu à peu l'échelle de rendu 3D si la carte graphique n'atteint pas la fréquence visée, et la remonte s'il y a de la marge. Remplace l'échelle de rendu 3D. MSAA désactivé tant qu'elle est active.",
			"Senkt die 3D-Renderskalierung schrittweise, wenn die Grafikkarte die Ziel-Bildrate verfehlt, und hebt sie wieder an, sobald Luft ist. Ersetzt die 3D-Renderskalierung. Solange sie aktiv ist, ist MSAA aus.",
			"Abbassa a poco a poco la scala di rendering 3D quando la scheda grafica non regge il frame rate obiettivo e la rialza quando c'è margine. Sostituisce la scala di rendering 3D. Mentre è attiva, l'MSAA è disattivato.",
			"Baja poco a poco la escala de renderizado 3D si la tarjeta gráfica no llega a la tasa objetivo y la sube cuando hay margen. Sustituye a la escala de renderizado 3D. Mientras está activada, el MSAA se desactiva.",
			"Понемногу снижает масштаб 3D-рендеринга, когда видеокарта не держит целевую частоту кадров, и повышает его, когда есть запас. Заменяет масштаб 3D-рендеринга. Пока включено, MSAA отключён.",
			"Stopniowo obniża skalę renderowania 3D, gdy karta graficzna nie osiąga docelowej liczby klatek, i podnosi ją, gdy jest zapas. Zastępuje skalę renderowania 3D. Gdy jest włączona, MSAA jest wyłączone.",
			"Postupně snižuje měřítko vykreslování 3D, když grafická karta nestíhá cílové snímky, a zvyšuje ho, když má rezervu. Nahrazuje měřítko vykreslování 3D. Když je zapnuté, MSAA je vypnuté.",
			"Fokozatosan csökkenti a 3D renderelési méretet, ha a videokártya nem tartja a célsebességet, és visszaemeli, ha van tartalék. A 3D renderelési méret helyett dönt. Amíg be van kapcsolva, az MSAA nem működik.",
			"グラフィックカードが目標フレームレートを保てないときに3D描画スケールを少しずつ下げ、余裕があれば戻します。オンの間は3D描画スケールの代わりに働き、MSAAは無効になります。",
			"그래픽 카드가 목표 프레임 속도를 유지하지 못하면 3D 렌더링 배율을 조금씩 낮추고, 여유가 생기면 다시 올립니다. 켜져 있는 동안 3D 렌더링 배율을 대신하며 MSAA는 꺼집니다.",
			"顯示卡無法維持目標影格率時逐步降低 3D 算繪比例，有餘裕時再調回。開啟時取代 3D 算繪比例，並關閉 MSAA。")
		.Add("REFII_SET_DRS_TARGET_FPS", "Dynamic Resolution Target", "Cible de la résolution dynamique", "Ziel der dynamischen Auflösung",
			"Obiettivo della risoluzione dinamica", "Objetivo de la resolución dinámica", "Цель динамического разрешения",
			"Cel rozdzielczości dynamicznej", "Cíl dynamického rozlišení", "Dinamikus felbontás célja", "動的解像度の目標",
			"동적 해상도 목표", "動態解析度目標")
		.Add("REFII_SET_DRS_TARGET_FPS_DESC",
			"The frames a second dynamic resolution holds. Auto uses the frame limit when there is one, else the display's refresh rate.",
			"Le nombre d'images par seconde que tient la résolution dynamique. Auto suit la limite d'images s'il y en a une, sinon la fréquence de l'écran.",
			"Die Bilder pro Sekunde, die die dynamische Auflösung hält. Auto folgt der Bildratenbegrenzung, falls gesetzt, sonst der Bildwiederholrate des Bildschirms.",
			"I fotogrammi al secondo che la risoluzione dinamica mantiene. Auto segue il limite di fotogrammi se c'è, altrimenti la frequenza dello schermo.",
			"Los fotogramas por segundo que mantiene la resolución dinámica. Automático sigue el límite de fotogramas si lo hay; si no, la frecuencia de la pantalla.",
			"Частота кадров, которую держит динамическое разрешение. «Авто» берёт ограничение кадров, если оно задано, иначе частоту обновления экрана.",
			"Liczba klatek na sekundę utrzymywana przez rozdzielczość dynamiczną. Automatycznie oznacza limit klatek, jeśli jest ustawiony, a w przeciwnym razie odświeżanie ekranu.",
			"Snímky za sekundu, které dynamické rozlišení drží. Automaticky použije omezení snímků, pokud je nastavené, jinak obnovovací frekvenci displeje.",
			"A dinamikus felbontás által tartott képkocka/másodperc. Az Automatikus a képkockakorlátot követi, ha van, különben a kijelző frissítési gyakoriságát.",
			"動的解像度が保つ1秒あたりのフレーム数です。自動はフレーム上限があればそれを、なければ画面のリフレッシュレートを使います。",
			"동적 해상도가 유지하는 초당 프레임 수입니다. 자동은 프레임 제한이 있으면 그 값을, 없으면 화면 주사율을 사용합니다.",
			"動態解析度維持的每秒影格數。自動會採用影格上限（若有設定），否則採用螢幕更新率。")
		.Add("REFII_SET_DRS_MIN_SCALE", "Dynamic Resolution Minimum", "Minimum de la résolution dynamique", "Minimum der dynamischen Auflösung",
			"Minimo della risoluzione dinamica", "Mínimo de la resolución dinámica", "Минимум динамического разрешения",
			"Minimum rozdzielczości dynamicznej", "Minimum dynamického rozlišení", "Dinamikus felbontás minimuma", "動的解像度の最小値",
			"동적 해상도 최소값", "動態解析度下限")
		.Add("REFII_SET_DRS_MIN_SCALE_DESC",
			"The lowest 3D render scale dynamic resolution goes to. Lower holds the frame rate in heavier scenes and looks softer.",
			"L'échelle de rendu 3D la plus basse que la résolution dynamique utilise. Plus bas tient mieux la fréquence dans les scènes lourdes, avec une image plus douce.",
			"Die niedrigste 3D-Renderskalierung der dynamischen Auflösung. Niedriger hält die Bildrate in schweren Szenen besser und wirkt weicher.",
			"La scala di rendering 3D più bassa usata dalla risoluzione dinamica. Più bassa regge meglio il frame rate nelle scene pesanti, con un'immagine più morbida.",
			"La escala de renderizado 3D más baja que usa la resolución dinámica. Más baja mantiene mejor la tasa en escenas pesadas y se ve más suave.",
			"Наименьший масштаб 3D-рендеринга для динамического разрешения. Ниже — частота кадров стабильнее в тяжёлых сценах, но картинка мягче.",
			"Najniższa skala renderowania 3D używana przez rozdzielczość dynamiczną. Niżej lepiej utrzymuje klatki w ciężkich scenach, ale obraz jest miększy.",
			"Nejnižší měřítko vykreslování 3D, na které dynamické rozlišení klesne. Nižší lépe drží snímky v náročných scénách a vypadá měkčí.",
			"A legkisebb 3D renderelési méret, ameddig a dinamikus felbontás lemegy. Alacsonyabb értékkel nehéz jelenetekben is tartja a sebességet, de lágyabb a kép.",
			"動的解像度が下げる3D描画スケールの下限です。低いほど重い場面でもフレームレートを保ちますが、柔らかく見えます。",
			"동적 해상도가 낮출 수 있는 3D 렌더링 배율의 최소값입니다. 낮을수록 무거운 장면에서도 프레임을 유지하지만 더 흐리게 보입니다.",
			"動態解析度可降到的最低 3D 算繪比例。越低越能在繁重場景維持影格率，但畫面較柔和。")
		.Add("REFII_SET_DRS_MAX_SCALE", "Dynamic Resolution Maximum", "Maximum de la résolution dynamique", "Maximum der dynamischen Auflösung",
			"Massimo della risoluzione dinamica", "Máximo de la resolución dinámica", "Максимум динамического разрешения",
			"Maksimum rozdzielczości dynamicznej", "Maximum dynamického rozlišení", "Dinamikus felbontás maximuma", "動的解像度の最大値",
			"동적 해상도 최대값", "動態解析度上限")
		.Add("REFII_SET_DRS_MAX_SCALE_DESC",
			"The highest 3D render scale dynamic resolution goes to. It starts here and comes back here whenever the graphics card has room.",
			"L'échelle de rendu 3D la plus haute que la résolution dynamique utilise. Elle part de là et y revient dès que la carte graphique a de la marge.",
			"Die höchste 3D-Renderskalierung der dynamischen Auflösung. Sie beginnt hier und kehrt hierher zurück, sobald die Grafikkarte Luft hat.",
			"La scala di rendering 3D più alta usata dalla risoluzione dinamica. Parte da qui e ci torna appena la scheda grafica ha margine.",
			"La escala de renderizado 3D más alta que usa la resolución dinámica. Empieza aquí y vuelve aquí en cuanto la tarjeta gráfica tiene margen.",
			"Наибольший масштаб 3D-рендеринга для динамического разрешения. С него всё начинается, и к нему оно возвращается, когда у видеокарты есть запас.",
			"Najwyższa skala renderowania 3D używana przez rozdzielczość dynamiczną. Od niej zaczyna i do niej wraca, gdy karta graficzna ma zapas.",
			"Nejvyšší měřítko vykreslování 3D, na které dynamické rozlišení stoupne. Začíná zde a vrací se sem, kdykoli má grafická karta rezervu.",
			"A legnagyobb 3D renderelési méret, ameddig a dinamikus felbontás felmegy. Innen indul, és ide tér vissza, amikor a videokártyának van tartaléka.",
			"動的解像度が上げる3D描画スケールの上限です。ここから始まり、グラフィックカードに余裕があればここへ戻ります。",
			"동적 해상도가 올릴 수 있는 3D 렌더링 배율의 최대값입니다. 여기서 시작하고, 그래픽 카드에 여유가 생기면 다시 여기로 돌아옵니다.",
			"動態解析度可升到的最高 3D 算繪比例。從這裡開始，顯示卡有餘裕時便回到這裡。");
}
