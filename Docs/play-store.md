# Publicar a Google Play

App: **com.DimaVJ.Stokos4** (la mateixa fitxa que l'app antiga). La V2 es publica com una actualització.

## Preparat al projecte
- `Stokos > Apply Android Player Settings` (`AndroidPlayerSetup`):
  - DimaVJ / Stokos4, versió **"El Pení"** (l'anterior era "Castellassa"), versionCode ≥ 9; Google Play té el 8;
  - minSdk 26 i targetSdk 36. L'Albert va demanar minSdk 24, però Unity 6.7 no baixa de l'API 26 (Android 8.0): els mòbils amb Android 7 es queden amb la versió antiga;
  - IL2CPP, **només ARM64** (decisió de l'Albert), només apaïsat;
  - signatura: keystore `E:\FEINES\Stokos-4_Virtual\KeyStore\Stokos4` (JKS, àlies `stokos4`, del 2014), idèntic byte per byte al `Stokos4_V2.0.rar\KeyStore\Stokos4.keystore`. Es fa servir al seu lloc, sense copiar-lo; Unity només en desa el camí;
  - Build Profiles: Android actiu, Build App Bundle (Google Play) activat, Export Project i Development Build desactivats;
  - icones (per defecte de 1024 px, adaptatives 6/6 i banner de TV 5/5);
  - identificador `com.DimaVJ.Stokos4` a totes les plataformes.
- Perfil de build `Assets/Settings/Build Profiles/Android Play Store.asset`:
  - **App Bundle (.aab)**, release, sense development;
  - taula de símbols natius dins el bundle, perquè Play Console pugui llegir els errors natius;
  - el perfil `Android™` de cada dia també té el Build App Bundle activat (ho va demanar l'Albert); per instal·lar directament al mòbil amb Build And Run, Unity instal·la a partir del bundle.
- `Stokos > Play Store > Build App Bundle (.aab)` (`PlayStoreBuild`):
  1. aplica els Player Settings;
  2. comprova la signatura;
  3. demana confirmació, amb la versió i el versionCode;
  4. compila per a ARM64;
  5. escriu `E:\FEINES\Stokos-4_Virtual_V2\BUILD\Stokos4-<versió>-<versionCode>.aab` i obre la carpeta.
- `Stokos > Play Store > Bump Version Code`: +1. **Cada pujada a Play necessita un versionCode més alt.** `Apply` no el fa baixar mai.

## Signatura (ho fa l'Albert)
El bundle s'ha de signar amb la clau de l'app (la de l'app antiga). El keystore és a `E:\FEINES\Stokos-4_Virtual\KeyStore\`; **no es copia mai dins el projecte ni al repo**.
1. El keystore i l'àlies `stokos4` ja els posa `AndroidPlayerSetup`, a Project Settings ▸ Player ▸ Android ▸ **Publishing Settings**.
2. Escriu-hi la contrasenya del keystore i la de l'àlies. Unity les oblida en tancar l'editor: s'han de tornar a escriure a cada sessió.
3. Si la fitxa té activada la **signatura d'apps de Play** (Play App Signing), la clau que es fa servir aquí és la de pujada (upload key). Si Play Console rebutja la signatura, mira a *Configuració ▸ Integritat de l'app* quina clau espera.

## A Play Console (ho fa l'Albert)
- Producció (o primer prova interna) ▸ Crea una versió ▸ puja el `.aab`. Notes de la versió: V2 refeta (multitouch, skins, presets, sortides estèreo/quad/binaural, reverb).
- Fitxa:
  - icona de 512 × 512: `RENDER\ICONS\icon-1024.png` reduïda;
  - captures noves, apaïsades;
  - imatge destacada de 1024 × 500 (la puc fer a partir del panell).
- Seguretat de les dades: l'app no recull ni comparteix dades (només desa presets i sortides al mòbil, `PlayerPrefs`) i no fa servir internet.
- Classificació de contingut: es manté. Sense anuncis.
- Llicència de l'original: CC BY-NC-SA 4.0. Es pot esmentar a la descripció.
