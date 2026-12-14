<p align="right"><a href="README.md">English</a></p>

<p align="center"><img src="docs/assets/banner-es.png" alt="SimulatorBench — Banco de exactitud Kmila contra GHDL" width="100%"></p>

<p align="center"><a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-3c82f6" alt="License: MIT"></a> <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-10-475569" alt=".NET 10"></a> <a href="https://kmila.com.mx"><img src="https://img.shields.io/badge/HDL-VHDL-475569" alt="VHDL"></a> <a href="https://github.com/Kmila9s/SimulatorBench/releases"><img src="https://img.shields.io/github/v/release/Kmila9s/SimulatorBench?color=3c82f6&label=release" alt="Release"></a></p>

<p align="center">
  <a href="https://kmila.com.mx/demo"><b>Prueba la demo en el navegador</b></a> · <a href="https://kmila.com.mx">Sitio web</a> · <a href="https://github.com/Kmila9s/Documentation/releases">Manual de usuario (PDF) y tesis</a>
</p>

## Qué es

El banco de exactitud de Kmila: cada caso se simula tal cual en Kmila y en GHDL y las formas de onda se comparan de forma estricta (nueve valores, incluido t = 0). Las diferencias conocidas se llevan en `known-gaps.json` con trinquete.

<p align="center"><img src="docs/assets/screenshot.png" alt="" width="90%"></p>

## Inicio rápido

```bash
# requiere el repo Kmila junto a este y GHDL 6 en el PATH
dotnet run -c Release -- list          # casos y sus variantes
dotnet run -c Release -- run           # tal cual, en proceso
```

## Dónde encaja

```mermaid
flowchart LR
  kmila["Kmila<br/>app · web · CLI"]
  debugger["Debugger"]
  interpreter["Interpreter"]
  parser["Parser"]
  librarycompiler["LibraryCompiler"]
  timemachine["TimeMachine"]
  practicevalidator["PracticeValidator"]
  simulatorbench["SimulatorBench"]
  tests["Tests"]
  ghdl["GHDL 6<br/>(referencia)"]
  kmila-->debugger
  kmila-->interpreter
  kmila-->librarycompiler
  debugger-->interpreter
  interpreter-->parser
  interpreter-->timemachine
  interpreter-->librarycompiler
  librarycompiler-->parser
  practicevalidator-->kmila
  simulatorbench-->kmila
  tests-->kmila
  practicevalidator-.->ghdl
  simulatorbench-.->ghdl
  classDef me fill:#3c82f6,stroke:#1d4ed8,color:#fff
  classDef other fill:#475569,stroke:#334155,color:#fff
  classDef ext fill:#94a3b8,stroke:#64748b,color:#0f172a
  class kmila,debugger,interpreter,parser,librarycompiler,timemachine,practicevalidator,tests other
  class ghdl ext
  class simulatorbench me
  click kmila "https://github.com/Kmila9s/Kmila"
  click debugger "https://github.com/Kmila9s/Debugger"
  click interpreter "https://github.com/Kmila9s/Interpreter"
  click parser "https://github.com/Kmila9s/Parser"
  click librarycompiler "https://github.com/Kmila9s/LibraryCompiler"
  click timemachine "https://github.com/Kmila9s/TimeMachine"
  click practicevalidator "https://github.com/Kmila9s/PracticeValidator"
  click simulatorbench "https://github.com/Kmila9s/SimulatorBench"
  click tests "https://github.com/Kmila9s/Tests"
```

<sub>Las flechas van de un proyecto a lo que usa (referencias de proyecto). El recuadro resaltado es este repositorio.</sub>

## Rendimiento (`perf`)

`dotnet run -c Release -- perf` simula cada caso en proceso y da el tiempo y los bytes asignados por caso (`--out ARCHIVO` escribe
una base, nunca encima de otra; `--check ARCHIVO` compara con una, `--tolerance` 10 % por omisión). Se relanza con
`DOTNET_TieredCompilation=0` para medir código ya compilado desde la primera pasada (`--tiered` mide con niveles, como antes de
v3.2.8), descarta una pasada de calentamiento y toma la mediana de 5. En un equipo cargado, comparar corridas intercaladas (A/B/A).

El motor a lo largo de la Fase 2, medido sin niveles sobre los 149 casos de v3.2.8 (3 pasadas por corrida, tres rondas A/B/A en un mismo equipo, mediana; cada
versión con su propio motor y TestKit, árboles desde sus tags):

| Versión | Tiempo (149 casos) | Asignado | Dispersión A/B/A |
|---|---:|---:|---:|
| v3.2.0 | 7 249 ms | 500,4 MB | 1,5 % |
| v3.2.1 | 7 255 ms | 502,3 MB | 0,5 % |
| v3.2.2 | 592 ms | 325,4 MB | 1,9 % |
| v3.2.3 | 542 ms | 324,0 MB | 2,9 % |
| v3.2.4 | 556 ms | 324,0 MB | 3,3 % |
| v3.2.5 | 586 ms | 308,7 MB | 0,5 % |
| v3.2.6 | 602 ms | 329,3 MB | 4,5 % |
| v3.2.7 | 594 ms | 291,1 MB | 2,6 % |
| v3.2.8 | 591 ms | 291,4 MB | 2,3 % |

v3.2.2 compila una vez (expresiones, opciones y cuerpos de subprogramas al cargar): ahí el tiempo baja doce veces; v3.2.5 (valores
empaquetados) y v3.2.7 (contexto por diseño) son donde baja la memoria.

## Documentación

- [Referencia técnica (arquitectura, API, historial de cambios)](docs/reference.md)
- [Manual de usuario (PDF) y tesis](https://github.com/Kmila9s/Documentation/releases)

## La familia Kmila

| | | |
|---|---|---|
| <img src="https://github.com/Kmila9s/Kmila/raw/main/docs/assets/icon.png" width="28" alt=""> | [**Kmila**](https://github.com/Kmila9s/Kmila) | Escribe, simula y depura HDL sin FPGA |
| <img src="https://github.com/Kmila9s/Parser/raw/main/docs/assets/icon.png" width="28" alt=""> | [**Parser**](https://github.com/Kmila9s/Parser) | Analizador léxico y sintáctico de VHDL para Kmila |
| <img src="https://github.com/Kmila9s/Interpreter/raw/main/docs/assets/icon.png" width="28" alt=""> | [**Interpreter**](https://github.com/Kmila9s/Interpreter) | Motor de simulación por ciclos delta y síntesis |
| <img src="https://github.com/Kmila9s/Debugger/raw/main/docs/assets/icon.png" width="28" alt=""> | [**Debugger**](https://github.com/Kmila9s/Debugger) | Validación estructural y lint de diseños VHDL |
| <img src="https://github.com/Kmila9s/LibraryCompiler/raw/main/docs/assets/icon.png" width="28" alt=""> | [**LibraryCompiler**](https://github.com/Kmila9s/LibraryCompiler) | Librerías IEEE, cláusulas use y primitivas |
| <img src="https://github.com/Kmila9s/TimeMachine/raw/main/docs/assets/icon.png" width="28" alt=""> | [**TimeMachine**](https://github.com/Kmila9s/TimeMachine) | Base de tiempo discreta: ticks, relojes y eventos |
| <img src="https://github.com/Kmila9s/PracticeValidator/raw/main/docs/assets/icon.png" width="28" alt=""> | [**PracticeValidator**](https://github.com/Kmila9s/PracticeValidator) | Valida cada práctica contra GHDL |
| <img src="https://github.com/Kmila9s/Tests/raw/main/docs/assets/icon.png" width="28" alt=""> | [**Tests**](https://github.com/Kmila9s/Tests) | Pruebas unitarias, de extremo a extremo y de rendimiento |
| <img src="https://github.com/Kmila9s/Documentation/raw/main/docs/assets/icon.png" width="28" alt=""> | [**Documentation**](https://github.com/Kmila9s/Documentation/releases) | Tesis y manual de usuario (PDF) |

## Contribuir

Se aceptan issues y merge requests; consulta [CONTRIBUTING.es.md](CONTRIBUTING.es.md).

## Licencia

MIT © 2026 Ulrich Tamayo Daniel. Consulta [LICENSE](LICENSE).

<sub>Desarrollado como Trabajo Terminal TT 2026-B059 en el IPN ESCOM (México).</sub>
