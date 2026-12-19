# Stokos-4 Virtual

**Stokos 4 synth, by Lluís Callejo (1974), Virtual release by Albert Callejo Amat**

L'Stokos-4 és un sintetitzador generatiu que Lluís Callejo Creus va construir a Barcelona el 1974: quatre mòduls que trien notes i ritmes a l'atzar dins dels límits que marquen els seus faders, knobs i galetes. Aquest projecte el recrea com a instrument virtual.

És la segona versió de l'Stokos-4 Virtual. La primera era una app d'Android (2014-2021) amb el so fet en Pure Data. Aquesta la refà a Unity, amb el so escrit de nou en C# a partir dels esquemes electrònics originals de 1974 i de gravacions de la màquina real.

*Stokos-4 is a generative synthesizer built in Barcelona in 1974 by Lluís Callejo Creus. This is its virtual recreation in Unity, with the sound rewritten in C# from the original 1974 schematics and recordings of the real machine.*

## Estat
En desenvolupament.
- Unity 6.7 (6000.7.0f1), UI Toolkit, Input System amb multitàctil.
- Destí: Android; més endavant iOS i escriptori.

## Organització
- `Assets/Stokos/Core`: el nucli de so, en C# pur, sense dependències de Unity.
- `Assets/Stokos/App`, `Panel`, `UI`, `Audio`: el panell, els controls i la sortida d'àudio.
- `Assets/Stokos/Tests`: tests (Edit Mode).
- `Docs`: anàlisi de la màquina real, dels esquemes i del patch antic, i decisions de disseny (en català).
- `scripts`: eines d'ajuda (Python).

## Llicència
[Creative Commons Reconeixement-NoComercial-CompartirIgual 4.0 Internacional (CC BY-NC-SA 4.0)](https://creativecommons.org/licenses/by-nc-sa/4.0/), com l'Stokos-4 Virtual original. Text complet a `LICENSE`.

Biblioteques de tercers: la tipografia OCR-A (John Sauter, domini públic; vegeu `Assets/Stokos/UI/Fonts/OCRA-LICENSE.txt`) i els paquets de Unity i NuGet de `Packages` i `Assets/Plugins`, cadascun amb la seva llicència.
