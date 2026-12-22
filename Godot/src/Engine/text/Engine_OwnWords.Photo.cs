namespace Refii.Text;

/// <summary>
/// PHOTO MODE'S NEW WORDS (9B-5b AAA-18): the focus, depth-of-field, guides and supersample rows,
/// and the gallery, in every culture <see cref="Cultures"/> states. Shared by every title; added to
/// <see cref="Shared"/> as it is built. The older Photo Mode words stay in the main table.
/// </summary>
public static partial class Engine_OwnWords
{
	/// <summary>Photo mode's newer words, added to <paramref name="table"/>.</summary>
	private static Table WithPhotoWords(Table table) => table
		.Add("REFII_PHOTO_SAVING", "Saving photo…", "Enregistrement de la photo…", "Foto wird gespeichert…",
			"Salvataggio della foto…", "Guardando la foto…", "Сохранение снимка…", "Zapisywanie zdjęcia…",
			"Ukládání fotografie…", "Fénykép mentése…", "写真を保存中…", "사진 저장 중…", "正在儲存相片…")
		.Add("REFII_PHOTO_FOCUS", "Focus distance", "Distance de mise au point", "Fokusdistanz", "Distanza di messa a fuoco",
			"Distancia de enfoque", "Дистанция фокуса", "Odległość ostrzenia", "Vzdálenost ostření", "Fókusztávolság",
			"ピント距離", "초점 거리", "對焦距離")
		.Add("REFII_PHOTO_FOCUS_OFF", "Off", "Désactivée", "Aus", "Disattivata", "Desactivada", "Выкл.", "Wył.", "Vyp.",
			"Ki", "オフ", "끔", "關閉")
		.Add("REFII_PHOTO_DEPTH_OF_FIELD", "Depth of field", "Profondeur de champ", "Schärfentiefe", "Profondità di campo",
			"Profundidad de campo", "Глубина резкости", "Głębia ostrości", "Hloubka ostrosti", "Mélységélesség",
			"被写界深度", "피사계 심도", "景深")
		.Add("REFII_PHOTO_GUIDES", "Guides", "Repères", "Hilfslinien", "Guide", "Guías", "Направляющие", "Linie pomocnicze",
			"Vodítka", "Segédvonalak", "ガイド", "안내선", "參考線")
		.Add("REFII_PHOTO_GUIDE_OFF", "None", "Aucun", "Keine", "Nessuna", "Ninguna", "Нет", "Brak", "Žádná", "Nincs",
			"なし", "없음", "無")
		.Add("REFII_PHOTO_GUIDE_THIRDS", "Thirds", "Tiers", "Drittel", "Terzi", "Tercios", "Трети", "Trójpodział",
			"Třetiny", "Harmadok", "三分割", "3분할", "三分法")
		.Add("REFII_PHOTO_GUIDE_LETTERBOX", "Letterbox", "Format cinéma", "Kinoformat", "Formato cinema", "Formato cine",
			"Широкий экран", "Format kinowy", "Kinoformát", "Mozis képarány", "シネスコ", "시네마 비율", "電影寬銀幕")
		.Add("REFII_PHOTO_GUIDE_BOTH", "Thirds + letterbox", "Tiers + cinéma", "Drittel + Kino", "Terzi + cinema",
			"Tercios + cine", "Трети + экран", "Trójpodział + kino", "Třetiny + kino", "Harmadok + mozi", "三分割＋シネスコ",
			"3분할 + 시네마", "三分法＋寬銀幕")
		.Add("REFII_PHOTO_SUPERSAMPLE", "Photo size", "Taille de la photo", "Fotogröße", "Dimensione foto", "Tamaño de foto",
			"Размер снимка", "Rozmiar zdjęcia", "Velikost fotky", "Fotó mérete", "写真サイズ", "사진 크기", "相片尺寸")
		.Add("REFII_PHOTO_CAMERA", "Camera", "Caméra", "Kamera", "Telecamera", "Cámara", "Камера", "Kamera", "Kamera",
			"Kamera", "カメラ", "카메라", "鏡頭")
		.Add("REFII_PHOTO_CAMERA_FREE", "Free", "Libre", "Frei", "Libera", "Libre", "Свободная", "Swobodna", "Volná",
			"Szabad", "フリー", "자유", "自由")
		.Add("REFII_PHOTO_CAMERA_ORBIT", "Orbit hero", "Autour du héros", "Um den Helden", "Attorno all'eroe",
			"Orbitar héroe", "Вокруг героя", "Wokół bohatera", "Kolem hrdiny", "Hős körül", "ヒーロー周回", "영웅 주위 회전",
			"環繞英雄")
		.Add("REFII_PHOTO_GALLERY", "Gallery", "Galerie", "Galerie", "Galleria", "Galería", "Галерея", "Galeria", "Galerie",
			"Galéria", "ギャラリー", "갤러리", "相簿")
		.Add("REFII_PHOTO_GALLERY_EMPTY", "No photos yet.", "Aucune photo pour l'instant.", "Noch keine Fotos.",
			"Ancora nessuna foto.", "Aún no hay fotos.", "Снимков пока нет.", "Brak zdjęć.", "Zatím žádné fotky.",
			"Még nincs fotó.", "写真はまだありません。", "아직 사진이 없습니다.", "尚無相片。")
		.Add("REFII_PHOTO_GALLERY_BROWSE", "Browse", "Parcourir", "Blättern", "Sfoglia", "Explorar", "Листать", "Przeglądaj",
			"Procházet", "Lapozás", "めくる", "넘기기", "瀏覽")
		.Add("REFII_PHOTO_GALLERY_TOUCH", "Tap left or right to browse, or here to go back.",
			"Touchez à gauche ou à droite pour parcourir, ou ici pour revenir.",
			"Links oder rechts tippen zum Blättern, hier tippen zum Zurückkehren.",
			"Tocca a sinistra o a destra per sfogliare, o qui per tornare.",
			"Toca a la izquierda o a la derecha para explorar, o aquí para volver.",
			"Коснитесь слева или справа, чтобы листать, или здесь, чтобы вернуться.",
			"Dotknij z lewej lub z prawej, aby przeglądać, albo tutaj, aby wrócić.",
			"Klepnutím vlevo nebo vpravo procházejte, sem se vrátíte.",
			"Koppints balra vagy jobbra a lapozáshoz, ide a visszalépéshez.",
			"左右をタップしてめくる。ここをタップして戻る。", "왼쪽이나 오른쪽을 탭해 넘기고, 여기를 탭해 돌아갑니다.",
			"點按左右兩側瀏覽，點按此處返回。");
}
