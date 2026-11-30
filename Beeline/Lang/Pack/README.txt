Beeline language file pack
==========================

English is built into Beeline. The other languages are the text files in the folder "lang":

  da.txt  Dansk (Danish)            fr.txt  Français (French)
  de.txt  Deutsch (German)          it.txt  Italiano (Italian)
  nb.txt  Norsk bokmål (Norwegian)  pl.txt  Polski (Polish)
  sv.txt  Svenska (Swedish)         nl.txt  Nederlands (Dutch)
  es.txt  Español (Spanish)         fi.txt  Suomi (Finnish)

They come with Beeline, in the folder "lang" next to the program. This pack is for when that folder is missing, or
when you want to change a translation or make a new one.

To use them
-----------
Put the folder "lang" next to the Beeline program (or in the data directory of Beeline, which is used first), and
choose the language with "set language de" (the code of the language; "set language en": English).

To change a translation
-----------------------
Edit the file. Each text is written in English, with the translation below it:

  en: "Delete file"
  pl: "Usuń plik"

A translation left empty is shown in English. Keep the placeholders ({0}) and the commands as they are.
"set language pl" reads the file again, so a change can be tried without restarting Beeline.

To add a language
-----------------
Copy one of the files, name it by the code of the language (pt.txt, cs.txt, pt-br.txt), change its first line to
name it ("# Beeline: Português (pt)") and the code in front of each translation ("pt:"), and translate the texts.

The files are UTF-8 text. See "Language files" in the user manual
(Beeline-User-Manual.md, next to Beeline) for more.
