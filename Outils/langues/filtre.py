"""Mots du filtre du tchat, par langue, écrits une seule fois pour le jeu et le serveur (catalogue.json, « CHAT »).
   python Outils/langues/filtre.py
Un mot courant dans une autre langue du jeu n'entre pas ici : « con » veut dire « avec » en espagnol et en italien,
« bite » veut dire « bouchée » en anglais, « retard » et « râpé » sont français, « シネマ » contient « シネ »."""
import json, os
F = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/StreamingAssets/yam/catalogue.json")
CHAT = {
 # Remplacés par des cœurs
 "mask": "merde putain conne chiant bordel cul fuck fucking fucked fucker fucks shit shitty bullshit damn crap ass dumbass jackass bastard piss pissed dick cock wtf stfu "
         "mierda joder carajo culo pendejo pendeja cojones cazzo merda bastardo minchia zoccola troia figa fica",
 # Message refusé
 "words": "pute putes pd tg ntm fdp nazi sex sexe sexy nude nudes porn porno kys whore whores slut sluts bitch bitches batard suicidetoi "
          "cunt faggots fag nigger niggers nigga retarded rapist raped pussy tits cum blowjob dildo pedophile pedophilia hentai onlyfans "
          "puta putas puto putos maricon maricones cabron cabrones hdp follar follame verga mamada sexo pedofilo pederasta matate suicidate violarte "
          "puttana puttane coglioni frocio froci sesso pompino ammazzati ucciditi pedofilia",
 # Refusés même collés ou coupés en morceaux
 "parts": "connard connasse salope encule niquetamere niquer filsdepute tagueule motherfuck asshole faggot killyourself sonofabitch pornhub "
          "hijodeputa gilipollas chupapolla stronzo stronza vaffanculo figliodiputtana coglione",
 # Selon le mot d'avant
 "after": {"con": "un le quel gros petit sale ce pauvre vrai trop tres tes vieux sacre du mon ton", "bite": "ma ta sa une grosse petite vos leur"},
 "raw_mask": "coño خرا خراء طز",
 "ar_words": "كس كسك كسمك زب زبي زبك طيز طيزك نيك انيك انيكك نيكني منيوك متناك متناكه شرموطه شرموط شراميط قحبه قحاب عاهره لوطي خول سكس سكسي اباحي اباحيه بورنو اغتصاب اغتصبك انتحر",
 "ar_parts": "كسامك كساختك شرموطه ابنالقحبه اقتلنفسك",
 "ja_parts": "ちんこ チンコ まんこ マンコ セックス せっくす 死ね 氏ね 殺す 殺してやる レイプ 強姦 援交 援助交際 ポルノ エロ動画 エロ画像 おっぱい オナニー 売春 キチガイ きちがい 自殺しろ ヤリマン やりまん 裸の写真",
 "ja_mask": "クソ うんこ 馬鹿野郎 バカ野郎",
 "reserved": "admin moderateur moderator modo support yamworld officiel staff systeme moderador moderatore amministratore soporte official oficial ufficiale",
 "raw_reserved": "管理者 管理人 運営 公式 مشرف الاداره مدير",
 # Informations personnelles : écritures comprises à l'identique par C# et JavaScript
 "pii": [
  "(^|[^a-z])(my|your|ur) (phone|phone number|cell number|address|password|school|last name|surname)([^a-z]|$)",
  "(^|[^a-z])(mi|tu) (numero|direccion|contrasena|escuela|colegio|instituto|telefono|apellido)([^a-z]|$)",
  "(^|[^a-z])((mio|tuo) (numero|indirizzo|cognome|telefono)|(mia|tua) (password|scuola))([^a-z]|$)",
  "[0-9]{1,5} [a-z]+ (street|road|avenue|lane|drive)([^a-z]|$)",
  "(^|[^a-z])(calle|avenida) [a-z ]{2,30} [0-9]{1,4}([^0-9]|$)",
  "(^|[^a-z])(abito|vivo) in (via|viale|corso|piazza) ",
  "رقمي|رقمك|رقم (هاتف|جوال|موبايل|تلفون)|عنواني|عنوانك|كلمه (السر|المرور)|مدرستي|مدرستك|سناب|انستا|انستغرام|انستجرام|واتساب|واتس اب|تيليجرام|تلغرام|ديسكورد|تيك توك",
  "電話番号|住所|本名|パスワード|暗証番号|どこの学校|どこ住み|どこに住|インスタ(?!ント)|ライン交換|line ?id|line交換|ディスコード|カカオトーク",
 ],
}
c = json.load(open(F, encoding="utf8"))
c["CHAT"] = CHAT
open(F, "w", encoding="utf8", newline="\n").write(json.dumps(c, ensure_ascii=False, indent=1))
print(sum(len(v.split()) for v in CHAT.values() if isinstance(v, str)), "mots")
