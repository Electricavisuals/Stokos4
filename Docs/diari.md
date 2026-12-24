# Diari de treball (xat amb Claude)

Resum de les converses: què has demanat, què has decidit i què s'ha fet, en paraules senzilles.
El detall tècnic és als altres documents (`maquina-real.md`, `esquemes-1974.md`, `control-map.md`, `ui.md`) i als commits.
Reconstruït el 2026-12-19 a partir de les converses desades i de git.

## 2026-12-16 i 17: de zero a l'app al mòbil

- **Fase 1:** anàlisi del patch de Pure Data → `patch-analysis.md`. Primer s'arreglen els bugs de l'app antiga; el so del patch, més endavant.
- **Git** creat. Unity amb l'SDK d'Android, targetSdk màxim (el del vivo 50).
- **UI:** s'hi porten tots els assets de l'app antiga i es munta el panell interactiu que mou el so (al principi l'editor només mostrava fons blau).
- **Primer build al mòbil:** funciona. (El Redmi no deixava instal·lar: permisos de MIUI.)
- **Barra de dalt** allargada un 30 % per la part central, amb més botons.
- **Skin vectorial** i després la skin **"línia"** (crema i vermell, com la foto del WhatsApp).
- **Panell del darrere (pàgina C, sortides):** aspecte de render 3D com la resta: ditades, rascades, reflex difús enfosquit al centre, cargols envellits, cable en forma de 8, nivells i +12 % de saturació.
- **Quad amb auriculars:** so binaural (tipus "8D") quan el dispositiu només té 2 canals.
- **Faders:** es poden escombrar amb el dit de costat o en diagonal.
- **Icona** de l'app antiga, amb totes les mides i la icona adaptativa d'Android.

## 2026-12-18: Play Store, presets, botons

- Identificador `com.DimaVJ.Stokos4` a tot arreu; banner d'Android TV.
- **Presets:** primer 4 caselles, després **per mòdul** (puc posar melodia en un i textura en un altre).
- Skins vectorials: els mòduls apagats s'esvaeixen.
- **Build per a Google Play** ("El Pení", targetSdk 36, ARM64, app bundle, keystore).
- Arrencada més equilibrada (llavor amb l'hora); mòdul 3 més greu i lent.
- El botó de skin passa a ser un cicle: foto → neta → línia → vectorial.
- **Botons de la franja** refets: quadrats, una lletra (P U 1 2 3 4 ! C), tipografia dels originals (Impact eixamplada). Panells de Config i Presets en crema.

## 2026-12-19: el so de la màquina de 1974

### Silencis i temps
- Els silencis sonaven massa regulars: era la fórmula del patch (silenci sempre entre 1× i 3× el mínim, alternança estricta nota/silenci).
- Amb el text de l'Elmer i la idea "no al peu de la lletra, detecta l'algorisme": nou **model de temps 1974** (rellotge + decisió a l'atzar a cada tic).
- Abans, **commit i etiqueta `engine-patch`**: l'últim motor del patch, per si mai cal recuperar-lo.
- Més espaiat, amb **frases**: notes soltes, grupuscles de tant en tant i silencis (el "percentatge de singularitat").
- Després, **només temps 1974**; el del patch fora.

### Alçades (mostres 04 i 05)
- **Les alçades no són temperades** (decisió teva, ferma): l'oscil·lador de la màquina era lineal en Hz, la tensió contínua, sense graella.
- La màquina feia alçades a l'atzar (04) i seqüències que es repeteixen (05).
- Les veus es barrejaven amb intermodulació (part del timbre).
- Simulació de les alçades en **HTML i PDF** (`simulacio-altures.html` / `.pdf`): l'app vs. el registre de la màquina.
- Es van provar tres models: ALTURES PATCH, ALTURES 1974 i ALTURES REAL (el registre de desplaçament dels esquemes i del correu de l'Elmer), amb un botó temporal al centre.
- **Decisió final (d'oïda): es queda ALTURES 1974.** Fora el patch, fora ALTURES REAL (recuperable al commit `3b1c292`) i fora el botó.
- "Slide" del patch: era el lligat entre notes, no un portament (ja no hi és, el patch ha marxat).

### Esquemes de 1974
- Analitzats per primer cop els 20 fulls de `PLÀNOLS\SCANNED_HR` → `esquemes-1974.md`. Són la font de veritat del so.

### Galetes
- **Com la màquina:** A-G = densitats (1/8 … 7/8 dels tics, amb un registre de 20 bits que fa grups i forats); R1-R4 = una nota a cada tic del rellotge del mòdul 1-4; KN = toca quan toca el mòdul anterior. Les frases es mantenen per sobre.
- En general: **la galeta decideix quan toca el mòdul; els faders decideixen l'alçada.**
- **El mòdul 1 és el mestre.** Els mòduls 2-4 tenen el switch "segueix l'1" (ara: esquerra = segueix, provisional).
- Parany: si el mòdul 4 segueix l'1 i l'1 està a KN, s'esperen l'un a l'altre i l'1 queda mut.

### Rang i rellotge (segons els textos)
- Fonts: text de Mestres Quadreny, **nota manuscrita de l'Andrés** ("Parámetros que definen el Stokos-4"), **correu de l'Elmer** (Josep Manuel Berenguer). L'"Espais sonors" és un tríptic, sense autor.
- **Alçades fins a 8 kHz** (no més: els aguts del Stokos molesten i es perd resolució del fader).
- **Rellotge: d'un so cada 8 s fins a 200 per segon**, com diu el text (switch ràpid ÷40).
- Les notes molt curtes (clics de 10 ms) són volgudes.

### Estat inicial i presets
- L'Stokos arrenca com la captura `Captures/INIT.jpeg`, amb només el mòdul 1 encès.
- Després, el **mòdul 1 nou** (la teva captura del vespre) = INIT 1; el mòdul 4 va amb el seu propi rellotge.
- Presets de fàbrica que no es poden sobreescriure: INIT 1-4, MELODY, TEXTURE, DRONE. "+ SAVE" afegeix USER 001…, **sempre demana el nom**; llista amb desplaçament; prement llarg, canviar el nom o esborrar.
- Esborrats USER 001 i 002 de l'editor.

### GitHub i llicència
- Projecte pujat a https://github.com/Electricavisuals/Stokos4 (amb l'etiqueta `engine-patch`).
- Llicència canviada de GPL a **CC BY-NC-SA 4.0**, amb README.

### Pàgina C (sortides)
- Botó **PLAY IN BACKGROUND**: continua sonant fora de l'app o amb la pantalla apagada (notificació obligatòria d'Android).
- **Retrat de Lluís Callejo** en punts de llum càlida entre els altaveus, com a l'altra app: apareix cada 30 s, pica l'ullet i s'apaga (el GIF verd d'oscil·loscopi, convertit en llum).
- **Cables** com les línies de l'ajuda: trams rectes, girs de 45° amb un xamfrà petit, separats de manera regular, sense trepitjar els números ni el retrat. Bafles col·locats sobre els buits per on pugen els cables.
- A sota de la barra de dalt, un tros del panell del davant (pels forats dels botons es veu el mateix que a la pàgina principal).

### Final del dia
- La teva **textura nova de l'ajuda** (`help.png`) i la versió d'Android 10 → commit "EL PENI FINAL 2026" (`ecce181`), pujat.

## 2026-12-22: zoom per mòdul
- Connectat el Unity MCP (calia fer login).
- Demanat: al mòbil tot és massa petit. Ara, a les skins foto i neta, **un toc sobre un mòdul l'amplia** (animació suau) fins a tota l'alçada sota la barra, centrat; llavors es pot editar. **Un toc a fora** torna a la vista general. Un sol mòdul alhora; la barra de dalt no es mou. Les skins digitals encara no.
- A la vista general els controls dels mòduls ja no es mouen amb el dit (només el BANG i la barra).
- El menú de presets agafa el mòdul ampliat.
- Primera versió: ampliava tot el panell. L'Albert la vol més elegant: ara el mòdul surt en una **targeta** (foto retallada al voltant dels controls, cantonades arrodonides, ombra) que creix fins al centre, i la resta del panell s'enfosqueix (menys la barra). Les nanses i la resta no s'amplien.
- A les targetes dels mòduls de l'esquerra s'hi veia la vora fosca i l'ombra de la nansa de la foto: ara les targetes es retallen dins la placa.

## 2026-12-24: zoom només als telèfons, i també a les skins digitals
- Demanat: que l'ampliació del mòdul només es faci als **telèfons** (no a les tablets), i també a les **skins digitals**.
- Fet: l'app mira la mida de la pantalla; a tablets i ordinador els controls es toquen directament, com abans del zoom. A la vectorial i a la "línia" la targeta té el seu propi aspecte.
- Demanat: que si algú intenta moure un control directament (toc llarg o arrossegant) **també s'ampliï**, i que el mateix dit segueixi movent el control que havia tocat. Fet, amb faders, knobs, galetes i interruptors.
- Provat a l'editor (tocs simulats); falta provar-ho en un telèfon i una tablet de veritat.
- Demanat: una mica d'**easing** als faders i als knobs, però no a les galetes. Fet: es mouen suaument fins al valor (uns 0,2 s); el so canvia a l'instant.
- Demanat: per sortir d'un mòdul ampliat n'hi ha prou de **tocar una zona sense controls**, també dins del mòdul. Fet.
- Commit "FUNCIONA FINAL 2026" (versió Android 11), pujat a GitHub.
- El commit d'abans del zoom és `eec27e2`, per si mai cal tornar-hi.

### Prova: panell d'alumini
- Demanat: el panell es veu apagat, com de pedra mate. Una versió del panell i de la barra més **metàl·lica** (alumini), sense arribar al flash ni al satinat.
- Fet, només com a **prova** (l'app encara fa servir el panell de sempre): gra de raspallat fi, to neutre i reflexos amples; lletres, cintes, cargols i ombres es conserven. Dues versions, A (suau) i B (més viva): captures a `Docs/proves-panell/`, script `scripts/build_metal_panel.py`.
- A l'Albert li agrada molt, però les nanses feien una ombra massa trista. Fet (A2): cares interiors aclarides, un reflex suau al llarg i gairebé sense ombra als costats de la xapa.
- Demanat: encara menys ombra a les nanses i una mica de brillantor a les parts externes. Fet (A3).
- Decidit: **ens quedem amb la A3**. Ja és el panell de l'app (skins foto i neta), i els panells de Config i Presets són del mateix to. Els originals en crema es guarden a `ArtSource/`.
- Demanat: la barra amb més especular. Fet: més clara, amb una línia de llum al llarg.
- Demanat: els botons premuts es veien més petits, i més glow. Fet: la imatge encesa s'aixafava a la mida de l'apagada; ara tenen la mateixa mida i un halo més ample i fort (`scripts/build_lit_buttons.py`).

### Ajuda i menús amb la mateixa estètica
- Demanat: que l'ajuda i els menús siguin com el panell nou, i el groc dels cartells en **gris blavós**. Fet: ajuda en alumini amb els cartells gris blavós (textos, foto i logos iguals), Config i Presets del mateix color, i el marc de la pàgina C en alumini.
- Commit "ESTETICA ALUMINI", pujat a GitHub.
- Demanat: la **icona** també en alumini, i els **paperets enganxats** al panell més blanquets. Fet: icona, fons i bàner nous; els cinc paperets, de color paper blanc vell, amb les lletres i les taques.
- Demanat: les ralles de llapis massa groguenques i el vermell massa estrident. Fet, al panell i a la icona: llapis en gris grafit i vermell una mica més apagat.
- Demanat: l'`ic_launcher` també en alumini, i els cartells de l'ajuda no tan blaus: un **blanc amb un toc, mai absolut**. Fet, i el mateix blanc trencat a Config i Presets.
- Els cartells en blanc quedaven massa cremats: ara són d'un gris de paper vell, amb un toc just de crema (ajuda, Config i Presets).
- Els **paperets del panell** també quedaven cremats: ara són del gris de paper vell. I el **BANG**, daurat, ara és gairebé d'alumini (també a l'ajuda).
- Commit "Alumini complements", pujat a GitHub.

### Prova: reflex que es mou amb el gir del telèfon
- Demanat: al panell, un reflex molt difús i tènue que segueixi el gir del dispositiu, i sobretot als **knobs**, que tenen un mapa especular que es pot girar.
- Fet: en inclinar el telèfon, la llum de la cara dels knobs gira (la ratlla no es mou) i una franja ampla i suau es desplaça per la xapa. No toca forats, cargols, lletres ni paperets. També al mòdul ampliat. Només a les skins foto.
- L'Albert ho vol més exagerat: els knobs giren el doble i el reflex de la xapa és una mica més fort.
- Provat a l'editor amb inclinacions simulades; falta veure-ho al telèfon.

### Cops al gir dels knobs i al zoom dels mòduls
- L'Albert veu cops al seu telèfon (ja hi eren abans del reflex). Decidit: les imatges es queden **senceres a tot arreu** (calen a les tablets i al zoom); s'arreglen les animacions.
- Fet: la targeta avança a cada fotograma i el temps no corre mentre es construeix; targeta, ratlla dels knobs i faders els mou el xip gràfic; els reflexos tapats no s'actualitzen, ni cap mentre la targeta es mou; la càmera ja no pinta cel ni HDR.
- Al telèfon continuava fent cops. Mesurat allà: el xip gràfic al 99,8% i estones a 18-19 fotogrames per segon; el processador, descansat. Les textures hi arribaven sense comprimir (2670 no és múltiple de 4).
- Idea de l'Albert: en lloc d'escalar tota la UI, moure una **captura** i convertir-la en UI en arribar. Fet, i la mateixa captura fa de fons fix mentre el mòdul és obert.
- També: textures en ASTC a mida completa, i l'ombra de la targeta només pinta la vora (abans, 12 capes senceres).
- La fluïdesa no es comprova a l'editor ("és enganyar-se"): falta mesurar-ho al telèfon.

### Galetes en alumini
- L'Albert: les galetes quedaven massa crema al costat del panell. Fet: cares d'alumini amb el mateix tornejat que els knobs, cos gris fosc en lloc de marró i sense halo crema. Originals a `ArtSource/RotarySwitches/`.

## Pendent

**Per provar al mòbil**
- Que el zoom surti al telèfon i no a la tablet.
- El zoom per mòdul: mida, velocitat de l'animació, si molesta no poder tocar res a la vista general.
- PLAY IN BACKGROUND amb la pantalla apagada.
- El menú de presets: que surti el teclat per posar el nom.
- Escoltar les galetes, el rellotge nou i INIT 4.

**Per decidir tu**
- Switch "segueix l'1" dels mòduls 2-4: quina posició vol dir seguir (ara esquerra).
- Etiqueta a la galeta mentre es gira ("D · 4/8", "R2", "KN")?
- Coses que he triat jo, provisionals: quins bits fan A, B i C de les galetes; que KN segueixi el mòdul anterior; les frases a sobre de les densitats; el ÷40 del rellotge (els esquemes donen ÷185).
- MELODY, TEXTURE i DRONE encara són provisionals.

**Google Play**
- En pujar-la, cal explicar per què sona en segon pla ("és un instrument musical").
- Les contrasenyes del keystore s'han de tornar a escriure a Unity a cada sessió.
- Els commits públics porten el teu Gmail com a autor.
