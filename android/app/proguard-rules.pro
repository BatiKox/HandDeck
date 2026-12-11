# Reguły R8 (minifikacja włączona w etapie 5). Biblioteki (OkHttp, Room, CameraX, Compose) dostarczają własne reguły.
-keepattributes *Annotation*, InnerClasses, Signature, RuntimeVisibleAnnotations
# kotlinx.serialization: serializatory klas aplikacji (protokół, konfiguracja pulpitu, budziki)
-keep,includedescriptorclasses class app.handdeck.**$$serializer { *; }
-keepclassmembers class app.handdeck.** { *** Companion; }
-keepclasseswithmembers class app.handdeck.** { kotlinx.serialization.KSerializer serializer(...); }
# czytelne ślady stosu w raportach błędów
-keepattributes SourceFile, LineNumberTable
-renamesourcefileattribute SourceFile