# amaSón · Guía de trabajo

- En las sesiones de Adrián trabaja en `rama-adri` salvo indicación distinta. Antes de editar comprueba la rama, el estado de Git y los cambios locales. Respeta las modificaciones ajenas. Si existe el archivo local `../../CONTEXTO-CODEX.md`, consúltalo para conocer los respaldos y tareas pendientes.
- La base del instituto es de **solo lectura**. No ejecutes migraciones, cambios de permisos, modificaciones de esquema ni escrituras de datos. Para probar escrituras utiliza datos temporales o una instancia local aislada. No pruebes el bloqueo escribiendo en el servidor.
- Para la base compartida usa exclusivamente `ConnectionStrings:AmaSonLectura` y `Datos:HuellaSha256`. No desactives la verificación TLS. Si cambia la huella, confírmala con el responsable. Mantén credenciales, tokens y secretos fuera de Git y de los registros.
- Conserva la separación entre la app MAUI, la API y los DTO compartidos. Reutiliza los estilos, fuentes y colores de amaSón. Evita cambios de diseño o dependencias ajenos a la tarea.
- Desde `app-dotnet`, comprueba los componentes afectados con `dotnet build src/AmaSonApi` y `dotnet build src/AmaSonReparto -p:EnWindows=true`. Para Android usa el SDK y JDK indicados en el README. No sobrescribas binarios en uso.
- Antes de entregar, revisa el diff y ejecuta `git diff --check`. Mantén temporales y resultados de compilación fuera del commit. Actualiza el README cuando cambien los pasos de arranque y el contexto local cuando cambie el estado del proyecto.
