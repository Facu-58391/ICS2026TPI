# Trabajo Práctico Integrador
## Desarrollo de Software
### Backend

## Introducción
Se desea desarrollar una plataforma de comercio electrónico (E-commerce). 
En esta primera etapa el objetivo es construir el módulo de Órdenes, permitiendo la gestión completa de éstas.

## Visión General del Producto
Del relevamiento preliminar se identificaron los siguientes requisitos:
- Los visitantes pueden consultar los productos sin necesidad de estar registrados o iniciar sesión.
- Para realizar un pedido se requiere el inicio de sesión.
- Una orden, para ser aceptada, debe incluir la información básica del cliente, envío y facturación.
- Antes de registrar la orden se debe verificar la disponibilidad de stock (o existencias) de los productos.
- Si la orden es exitosa hay que actualizar el stock de cada producto.
- Se deben poder consultar órdenes individuales o listar varias con posibilidad de filtrado.
- Será necesario el cambio de estado de una orden a medida que avanza en su ciclo de vida.
- Los administradores solo pueden gestionar los productos (alta, modificación y baja) y actualizar el estado de la orden.
- Los clientes pueden crear y consultar órdenes.

[Documento completo](https://frtutneduar.sharepoint.com/:b:/s/DSW2025/ETueAd4rTe1Gilj_Yfi64RYB5oz9s2dOamxKSfMFPREbiA?e=azZcwg) 

## Alcance para el Primer Parcial
> [!IMPORTANT]
> Del apartado `IMPLEMENTACIÓN` (Pag. 7), completo hasta el punto `6` (inclusive)


### Características de la Solución

- Lenguaje: C# 12.0
- Plataforma: .NET 8

## Inicialización de bases de datos

El arranque de la API no aplica migraciones. Las migraciones de `Dsw2025TpiContext`
y `AuthenticateContext` deben ejecutarse mediante un procedimiento operativo
controlado antes de iniciar la aplicación. El esquema debe existir para que el
seeding o la inicialización de roles puedan ejecutarse.

`DatabaseInitialization:EnableAutoSeeding` y
`DatabaseInitialization:EnableRoleInitialization` tienen valor `false` por
defecto tanto en `appsettings.json` como en `appsettings.Development.json`. Con
ambas opciones deshabilitadas, el inicio no crea un scope ni resuelve servicios
de base de datos o roles. `/healthcheck` continúa disponible.

En una base de datos local descartable ya aprovisionada, las opciones se pueden
habilitar de forma explícita mediante variables de entorno:

```text
DatabaseInitialization__EnableAutoSeeding=true
DatabaseInitialization__EnableRoleInitialization=true
```

El seeding consulta las tablas existentes antes de ejecutarse, pero no está
protegido contra carreras entre varias instancias. No habilitar
`EnableAutoSeeding` en despliegues productivos normales. En Azure, configurar
explícitamente ambas opciones como `false`:

```text
DatabaseInitialization__EnableAutoSeeding=false
DatabaseInitialization__EnableRoleInitialization=false
```

En producción, aprovisionar el esquema y los roles mediante un procedimiento
explícito y trazable, separado del arranque de la API. Si más adelante se requiere
seeding productivo, implementarlo como comando o job de ejecución única con
autorización y trazabilidad, no como inicialización automática de cada instancia.
