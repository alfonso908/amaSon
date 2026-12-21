/* =========================================================================
   amaSón · Manual de usuario
   Comportamiento de la web (sin dependencias)
   ========================================================================= */

(function () {
  "use strict";

  var IDIOMA_CLAVE = "amason-idioma";
  var raiz = document.documentElement;

  /* ---------------------------------------------------------------------
     Idioma ES / EN
     --------------------------------------------------------------------- */

  function textosDeIdioma(idioma) {
    return document.querySelectorAll("[data-es][data-en]");
  }

  function aplicarIdioma(idioma) {
    if (idioma !== "en") {
      idioma = "es";
    }

    raiz.lang = idioma;

    textosDeIdioma(idioma).forEach(function (nodo) {
      nodo.textContent = nodo.getAttribute("data-" + idioma);
    });

    /* Contenido con formato (negritas, enlaces): es texto estático del manual. */
    document.querySelectorAll("[data-es-html][data-en-html]").forEach(function (nodo) {
      nodo.innerHTML = nodo.getAttribute("data-" + idioma + "-html");
    });

    document.querySelectorAll("[data-es-placeholder][data-en-placeholder]").forEach(function (nodo) {
      nodo.setAttribute("placeholder", nodo.getAttribute("data-" + idioma + "-placeholder"));
    });

    document.querySelectorAll("[data-es-alt][data-en-alt]").forEach(function (nodo) {
      nodo.setAttribute("alt", nodo.getAttribute("data-" + idioma + "-alt"));
    });

    document.querySelectorAll("[data-es-aria][data-en-aria]").forEach(function (nodo) {
      nodo.setAttribute("aria-label", nodo.getAttribute("data-" + idioma + "-aria"));
    });

    document.querySelectorAll("[data-es-title][data-en-title]").forEach(function (nodo) {
      nodo.setAttribute("title", nodo.getAttribute("data-" + idioma + "-title"));
    });

    var titulo = raiz.getAttribute("data-titulo-" + idioma);
    if (titulo) {
      document.title = titulo;
    }

    document.querySelectorAll("[data-idioma]").forEach(function (boton) {
      boton.setAttribute("aria-pressed", String(boton.getAttribute("data-idioma") === idioma));
    });

    try {
      localStorage.setItem(IDIOMA_CLAVE, idioma);
    } catch (error) {
      /* Sin almacenamiento: el idioma dura lo que dure la página. */
    }
  }

  document.querySelectorAll("[data-idioma]").forEach(function (boton) {
    boton.addEventListener("click", function () {
      aplicarIdioma(boton.getAttribute("data-idioma"));
    });
  });

  /* Aplica el idioma guardado (o el español) al cargar la página. */
  var idiomaInicial = raiz.lang === "en" ? "en" : "es";
  try {
    idiomaInicial = localStorage.getItem(IDIOMA_CLAVE) === "en" ? "en" : "es";
  } catch (error) {
    /* Sin almacenamiento: se usa el idioma del documento. */
  }
  aplicarIdioma(idiomaInicial);

  /* ---------------------------------------------------------------------
     Menú de la cabecera en móvil
     --------------------------------------------------------------------- */

  var botonMenu = document.querySelector("[data-menu-boton]");
  var menu = document.getElementById("menu-principal");

  function cerrarMenu() {
    if (!menu || !botonMenu) {
      return;
    }
    menu.classList.remove("abierto");
    botonMenu.setAttribute("aria-expanded", "false");
  }

  if (botonMenu && menu) {
    botonMenu.addEventListener("click", function () {
      var abierto = menu.classList.toggle("abierto");
      botonMenu.setAttribute("aria-expanded", String(abierto));
    });

    menu.addEventListener("click", function (evento) {
      if (evento.target.closest("a")) {
        cerrarMenu();
      }
    });

    document.addEventListener("keydown", function (evento) {
      if (evento.key === "Escape") {
        cerrarMenu();
      }
    });
  }

  /* ---------------------------------------------------------------------
     Índice lateral en móvil
     --------------------------------------------------------------------- */

  var botonIndice = document.querySelector("[data-indice-boton]");
  var panelIndice = document.getElementById("indice-panel");

  if (botonIndice && panelIndice) {
    botonIndice.addEventListener("click", function () {
      var abierto = panelIndice.classList.toggle("abierto");
      botonIndice.setAttribute("aria-expanded", String(abierto));
    });

    panelIndice.addEventListener("click", function (evento) {
      if (evento.target.closest("a") && window.matchMedia("(max-width: 900px)").matches) {
        panelIndice.classList.remove("abierto");
        botonIndice.setAttribute("aria-expanded", "false");
      }
    });
  }

  /* ---------------------------------------------------------------------
     Buscador del índice
     --------------------------------------------------------------------- */

  var buscador = document.querySelector("[data-buscador-indice]");
  var enlacesIndice = Array.prototype.slice.call(
    document.querySelectorAll(".indice__enlace")
  );
  var sinResultados = document.querySelector("[data-indice-vacio]");

  function normalizar(texto) {
    return (texto || "")
      .toLowerCase()
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .trim();
  }

  if (buscador && enlacesIndice.length) {
    buscador.addEventListener("input", function () {
      var consulta = normalizar(buscador.value);
      var visibles = 0;

      enlacesIndice.forEach(function (enlace) {
        var coincide = !consulta || normalizar(enlace.textContent).indexOf(consulta) !== -1;
        enlace.hidden = !coincide;
        if (coincide) {
          visibles += 1;
        }
      });

      if (sinResultados) {
        sinResultados.hidden = visibles !== 0;
      }
    });

    buscador.addEventListener("keydown", function (evento) {
      if (evento.key !== "Enter") {
        return;
      }
      evento.preventDefault();
      var primero = enlacesIndice.filter(function (enlace) {
        return !enlace.hidden;
      })[0];
      if (primero) {
        primero.click();
        if (window.matchMedia("(max-width: 900px)").matches) {
          var panel = document.getElementById("indice-panel");
          var boton = document.querySelector("[data-indice-boton]");
          if (panel) panel.classList.remove("abierto");
          if (boton) boton.setAttribute("aria-expanded", "false");
        }
      }
    });
  }

  /* ---------------------------------------------------------------------
     Sección activa del índice (scrollspy)
     --------------------------------------------------------------------- */

  var contenido = document.querySelector(".manual__contenido");

  if (contenido && enlacesIndice.length) {
    var anclas = Array.prototype.slice.call(
      contenido.querySelectorAll("[id]")
    );

    var mapa = {};
    enlacesIndice.forEach(function (enlace) {
      var destino = enlace.getAttribute("href");
      if (destino && destino.charAt(0) === "#") {
        mapa[destino.slice(1)] = enlace;
      }
    });

    var activo = null;
    var pendiente = false;

    function actualizarActivo() {
      pendiente = false;
      var limite = (parseInt(getComputedStyle(raiz).getPropertyValue("--altura-cabecera"), 10) || 72) + 48;
      var actual = null;

      for (var i = 0; i < anclas.length; i += 1) {
        var ancla = anclas[i];
        if (!mapa[ancla.id]) {
          continue;
        }
        if (ancla.getBoundingClientRect().top <= limite) {
          actual = ancla.id;
        } else {
          break;
        }
      }

      if (!actual && anclas.length) {
        actual = anclas[0].id;
      }

      if (actual === activo) {
        return;
      }

      activo = actual;

      enlacesIndice.forEach(function (enlace) {
        enlace.classList.toggle(
          "activo",
          enlace.getAttribute("href") === "#" + actual
        );
        if (enlace.classList.contains("activo")) {
          enlace.setAttribute("aria-current", "location");
        } else {
          enlace.removeAttribute("aria-current");
        }
      });
    }

    function alDesplazar() {
      if (!pendiente) {
        pendiente = true;
        window.requestAnimationFrame(actualizarActivo);
      }
    }

    window.addEventListener("scroll", alDesplazar, { passive: true });
    window.addEventListener("resize", alDesplazar);
    actualizarActivo();
  }

  /* ---------------------------------------------------------------------
     Progreso de lectura y volver arriba
     --------------------------------------------------------------------- */

  var barra = document.querySelector("[data-progreso]");
  var volverArriba = document.querySelector("[data-volver-arriba]");

  function actualizarProgreso() {
    var alturaDocumento = document.documentElement.scrollHeight - window.innerHeight;
    var proporcion = alturaDocumento > 0 ? window.scrollY / alturaDocumento : 0;
    proporcion = Math.min(1, Math.max(0, proporcion));

    if (barra) {
      barra.style.width = (proporcion * 100).toFixed(2) + "%";
    }

    if (volverArriba) {
      volverArriba.classList.toggle("visible", window.scrollY > 640);
    }
  }

  if (barra || volverArriba) {
    var progresoPendiente = false;
    window.addEventListener("scroll", function () {
      if (progresoPendiente) {
        return;
      }
      progresoPendiente = true;
      window.requestAnimationFrame(function () {
        progresoPendiente = false;
        actualizarProgreso();
      });
    }, { passive: true });
    actualizarProgreso();
  }

  if (volverArriba) {
    volverArriba.addEventListener("click", function () {
      window.scrollTo({ top: 0, behavior: "smooth" });
      var primero = document.querySelector(".saltar-enlace");
      if (primero) {
        primero.focus({ preventScroll: true });
      }
    });
  }

  /* ---------------------------------------------------------------------
     Año actual en el pie
     --------------------------------------------------------------------- */

  document.querySelectorAll("[data-anio]").forEach(function (nodo) {
    nodo.textContent = String(new Date().getFullYear());
  });
})();
