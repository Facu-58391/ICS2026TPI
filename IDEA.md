Proyecto de estudio. Ecomerce sencillo con back en c# y .NET y front react.

# Pasos a seguir para la configuración de los puertos.

## Paso 1:

### Ejecutar
en la terminal: <backend\Dsw2025Tpi.Api> dotnet run
en otra terminal: <frontend> npm run dev

### Revisar puertos de ejecución
Al ejecutar, sale algo como:
backend: Now listening on: http://localhost:[numerito]
frontend: Local:   http://localhost:[numerito]/
Copiar estos puertos sin /

## Paso 2:
Reemplazar los puertos en los archivos:
<.env.development> y <vite.config.js> VITE_BACKEND_URL=http://localhost:[numerito]
y en <appsettings.Development.json> "Cors": {
 "AllowedOrigins": [ "http://localhost:[numerito]" ]
 },
