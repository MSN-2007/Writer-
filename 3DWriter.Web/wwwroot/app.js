(() => {
  const $ = (id) => document.getElementById(id);

  let allFonts = [];
  let presets = [];
  let selectedFont = "cursive";
  let importedTables = [];
  let lastResult = null;
  let pageIndex = 0;
  let simTimer = null;
  let debounceTimer = null;

  const elements = {
    fontDropdownBtn: $("fontDropdownBtn"),
    fontDropdownMenu: $("fontDropdownMenu"),
    selectedFontLabel: $("selectedFontLabel"),
    simpleFontsOnly: $("simpleFontsOnly"),
    fileUpload: $("fileUpload"),
    themeToggle: $("themeToggle"),
    inputText: $("inputText"),
    fontScale: $("fontScale"),
    fontMmReadout: $("fontMmReadout"),
    variation: $("variation"),
    variationReadout: $("variationReadout"),
    seed: $("seed"),
    previewSvg: $("previewSvg"),
    simSvg: $("simSvg"),
    simScrubber: $("simScrubber"),
    simMoveLabel: $("simMoveLabel"),
    simShowTravel: $("simShowTravel"),
    simMetrics: $("simMetrics"),
    btnSimPlay: $("btnSimPlay"),
    btnSimReset: $("btnSimReset"),
    gcodeOutput: $("gcodeOutput"),
    gcodeLineCount: $("gcodeLineCount"),
    pageIndicator: $("pageIndicator"),
    btnPrevPage: $("btnPrevPage"),
    btnNextPage: $("btnNextPage"),
    presetSelect: $("presetSelect"),
    pageSizeSelect: $("pageSizeSelect"),
    statusLeft: $("statusLeft"),
    statusCenter: $("statusCenter"),
  };

  function getRequestPayload() {
    return {
      text: elements.inputText.value,
      fontName: selectedFont,
      pageWidthMm: parseFloat($("pageW").value) || 210,
      pageHeightMm: parseFloat($("pageH").value) || 297,
      marginLeftMm: parseFloat($("marginL").value) || 0,
      marginRightMm: parseFloat($("marginR").value) || 0,
      marginTopMm: parseFloat($("marginT").value) || 0,
      marginBottomMm: parseFloat($("marginB").value) || 0,
      fontScale: parseFloat(elements.fontScale.value) || 0.2,
      lineSpacingMm: parseFloat($("lineGap").value) || 0,
      ruledLinePitchMm: parseFloat($("ruledPitch").value) || 0,
      letterSpacingUnits: parseFloat($("letterSpacing").value) || 0,
      handwritingVariationPercent: parseInt(elements.variation.value, 10) || 0,
      variationSeed: parseInt(elements.seed.value, 10) || 42,
      penUpCommand: $("penUp").value.trim() || "M3 S300",
      penDownCommand: $("penDown").value.trim() || "M3 S650",
      penMoveWaitSeconds: parseFloat($("penWait").value) || 0.3,
      pauseCommand: $("pauseCmd").value.trim() || "M0",
      pageBreakCommand: $("breakCmd").value.trim() || "M0",
      travelSpeedMmPerSec: parseFloat($("travelSpeed").value) || 120,
      drawSpeedMmPerSec: parseFloat($("drawSpeed").value) || 50,
      invertX: $("invX").checked,
      invertY: $("invY").checked,
      swapXY: $("swapXY").checked,
      allowNegativeTravel: $("allowNeg").checked,
      dryRun: $("dryRun").checked,
      singleFileWithM0: $("singleFileM0").checked,
      drawTables: $("drawTables").checked,
      drawEquations: $("drawEquations").checked,
      tables: importedTables,
    };
  }

  function renderFontDropdown() {
    const simpleOnly = elements.simpleFontsOnly.checked;
    const simple = allFonts.filter((f) => f.isSimple);
    const complex = simpleOnly ? [] : allFonts.filter((f) => !f.isSimple);
    const menu = elements.fontDropdownMenu;
    menu.innerHTML = "";

    const appendGroup = (title, items) => {
      if (!items.length) return;
      const hdr = document.createElement("div");
      hdr.className = "font-section-hdr";
      hdr.textContent = title;
      menu.appendChild(hdr);

      for (const f of items) {
        const row = document.createElement("div");
        row.className = "font-item" + (f.name === selectedFont ? " selected" : "");
        row.innerHTML = `
          <span>${f.name}</span>
          <div class="font-strip">
            <svg viewBox="0 0 ${Math.max(260, f.previewWidth)} 32" preserveAspectRatio="xMinYMid meet">
              <path d="${f.previewSvgPath}" fill="none" stroke="#333" stroke-width="1.1" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
          </div>`;
        row.addEventListener("click", () => {
          selectedFont = f.name;
          elements.selectedFontLabel.textContent = f.name;
          menu.classList.add("hidden");
          renderFontDropdown();
          scheduleGenerate();
        });
        menu.appendChild(row);
      }
    };

    appendGroup("Simple fonts", simple);
    appendGroup("Complex fonts", complex);
  }

  function renderPreviewPage() {
    if (!lastResult || !lastResult.pages || !lastResult.pages.length) {
      elements.previewSvg.innerHTML = "";
      elements.pageIndicator.textContent = "Page 0 of 0";
      return;
    }

    pageIndex = Math.max(0, Math.min(pageIndex, lastResult.pages.length - 1));
    const page = lastResult.pages[pageIndex];
    const req = getRequestPayload();
    const w = req.pageWidthMm;
    const h = req.pageHeightMm;

    let ruledLines = "";
    if (req.ruledLinePitchMm > 0.5) {
      for (let y = req.marginTopMm; y <= h - req.marginBottomMm + 0.01; y += req.ruledLinePitchMm) {
        ruledLines += `<line x1="${req.marginLeftMm}" y1="${y}" x2="${w - req.marginRightMm}" y2="${y}" stroke="#dce8f6" stroke-width="0.35" />`;
      }
    }

    elements.previewSvg.setAttribute("viewBox", `0 0 ${w} ${h}`);
    elements.previewSvg.innerHTML = `
      <rect x="0" y="0" width="${w}" height="${h}" fill="#ffffff" stroke="#888" stroke-width="0.6" />
      <rect x="${req.marginLeftMm}" y="${req.marginTopMm}" width="${Math.max(0, w - req.marginLeftMm - req.marginRightMm)}" height="${Math.max(0, h - req.marginTopMm - req.marginBottomMm)}" fill="none" stroke="#dc8c8c" stroke-width="0.4" stroke-dasharray="2,2" />
      ${ruledLines}
      <path d="${page.svgPath}" fill="none" stroke="#0d2b8a" stroke-width="0.45" stroke-linecap="round" stroke-linejoin="round" />`;

    elements.pageIndicator.textContent = `Page ${pageIndex + 1} of ${lastResult.pages.length}`;
    elements.btnPrevPage.disabled = pageIndex <= 0;
    elements.btnNextPage.disabled = pageIndex >= lastResult.pages.length - 1;
  }

  function renderSimulator() {
    if (!lastResult || !lastResult.simulation) {
      elements.simSvg.innerHTML = "";
      return;
    }
    const sim = lastResult.simulation;
    const segs = sim.segments || [];
    const req = getRequestPayload();
    const count = Math.min(segs.length, parseInt(elements.simScrubber.value, 10) || 0);
    const showTravel = elements.simShowTravel.checked;

    const minX = Math.min(0, sim.minX);
    const maxX = Math.max(req.pageWidthMm, sim.maxX);
    const minY = Math.min(0, sim.minY);
    const maxY = Math.max(req.pageHeightMm, sim.maxY);

    let ink = "";
    let travel = "";
    for (let i = 0; i < count; i++) {
      const s = segs[i];
      if (s.d) ink += `M${s.x1},${s.y1}L${s.x2},${s.y2}`;
      else if (showTravel) travel += `M${s.x1},${s.y1}L${s.x2},${s.y2}`;
    }

    let head = "";
    if (count > 0) {
      const last = segs[count - 1];
      head = `<circle cx="${last.x2}" cy="${last.y2}" r="2.2" fill="${last.d ? "#1a9f3c" : "#e5534b"}" stroke="#000" stroke-width="0.4" />`;
    }

    elements.simSvg.setAttribute("viewBox", `${minX - 5} ${minY - 5} ${maxX - minX + 10} ${maxY - minY + 10}`);
    elements.simSvg.innerHTML = `
      <rect x="0" y="0" width="${req.pageWidthMm}" height="${req.pageHeightMm}" fill="#fff" stroke="#888" stroke-width="0.6" />
      <line x1="-3" y1="0" x2="3" y2="0" stroke="red" stroke-width="0.5" />
      <line x1="0" y1="-3" x2="0" y2="3" stroke="red" stroke-width="0.5" />
      ${travel ? `<path d="${travel}" fill="none" stroke="rgba(220,110,110,0.55)" stroke-width="0.35" />` : ""}
      ${ink ? `<path d="${ink}" fill="none" stroke="#0d2b8a" stroke-width="0.55" stroke-linecap="round" />` : ""}
      ${head}`;

    elements.simMoveLabel.textContent = `Move ${count}/${segs.length}`;
  }

  function applyResult(data) {
    if (!data.success) {
      lastResult = null;
      elements.statusCenter.textContent = `Error: ${data.error || "Generation failed"}`;
      renderPreviewPage();
      return;
    }

    lastResult = data;
    pageIndex = 0;
    elements.fontMmReadout.textContent = `${data.fontHeightMm} mm`;
    elements.statusLeft.textContent = `Font: ${selectedFont}`;
    const skip = data.skippedReport ? ` | ${data.skippedReport}` : "";
    elements.statusCenter.textContent = `Pages: ${data.pages.length} | Points: ${data.originalPoints} -> ${data.simplifiedPoints} | Height: ${data.fontHeightMm}mm | Step: ${data.effectiveStepMm}mm${skip}`;

    elements.gcodeOutput.value = data.combinedGCode || "";
    const lineCount = elements.gcodeOutput.value.split("\n").length;
    elements.gcodeLineCount.textContent = `${lineCount} lines`;

    const sim = data.simulation;
    elements.simScrubber.max = Math.max(1, (sim.segments || []).length);
    elements.simScrubber.value = (sim.segments || []).length;
    elements.simMetrics.textContent =
      `Path: ${sim.totalPathLengthMm}mm (Ink: ${sim.penDownLengthMm}mm, Travel: ${sim.penUpLengthMm}mm) | Lifts: ${sim.penLiftCount} | Pauses (M0/M1): ${sim.pagePauseCount} | Time: ${sim.estimatedTimeSeconds}s | M2: ${sim.endedWithProgramEnd}`;

    renderPreviewPage();
    renderSimulator();
  }

  async function generateNow() {
    try {
      const resp = await fetch("/api/generate", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(getRequestPayload()),
      });
      const data = await resp.json();
      applyResult(data);
    } catch (err) {
      elements.statusCenter.textContent = `Network error: ${err.message}`;
    }
  }

  function scheduleGenerate() {
    clearTimeout(debounceTimer);
    debounceTimer = setTimeout(generateNow, 250);
  }

  function insertAtCaret(marker) {
    const ta = elements.inputText;
    const start = ta.selectionStart ?? ta.value.length;
    const end = ta.selectionEnd ?? start;
    const text = `\n${marker}\n`;
    ta.value = ta.value.slice(0, start) + text + ta.value.slice(end);
    ta.selectionStart = ta.selectionEnd = start + text.length;
    ta.focus();
    scheduleGenerate();
  }

  function applyPreset(p) {
    if (!p) return;
    selectedFont = p.fontName || "cursive";
    elements.selectedFontLabel.textContent = selectedFont;
    $("pageW").value = p.pageWidthMm;
    $("pageH").value = p.pageHeightMm;
    $("marginL").value = p.marginLeftMm;
    $("marginR").value = p.marginRightMm;
    $("marginT").value = p.marginTopMm;
    $("marginB").value = p.marginBottomMm;
    elements.fontScale.value = p.fontScale;
    $("lineGap").value = p.lineSpacingMm;
    $("ruledPitch").value = p.ruledLinePitchMm;
    $("letterSpacing").value = p.letterSpacingUnits;
    elements.variation.value = p.handwritingVariationPercent;
    elements.variationReadout.textContent = `${p.handwritingVariationPercent}%`;
    elements.seed.value = p.variationSeed;
    renderFontDropdown();
    scheduleGenerate();
  }

  function populatePresets() {
    const savedLocal = JSON.parse(localStorage.getItem("3dw_custom_presets") || "[]");
    const combined = [...presets, ...savedLocal];
    elements.presetSelect.innerHTML = "";
    for (const p of combined) {
      const opt = document.createElement("option");
      opt.value = p.presetName;
      opt.textContent = p.presetName;
      elements.presetSelect.appendChild(opt);
    }
    elements.presetSelect.onchange = () => {
      const found = combined.find((x) => x.presetName === elements.presetSelect.value);
      applyPreset(found);
    };
  }

  // Event wiring
  elements.fontDropdownBtn.addEventListener("click", (e) => {
    e.stopPropagation();
    elements.fontDropdownMenu.classList.toggle("hidden");
  });
  document.addEventListener("click", (e) => {
    if (!e.target.closest("#fontDropdown")) elements.fontDropdownMenu.classList.add("hidden");
  });
  elements.simpleFontsOnly.addEventListener("change", renderFontDropdown);

  elements.themeToggle.addEventListener("click", () => {
    const isDark = document.body.classList.toggle("dark");
    elements.themeToggle.textContent = isDark ? "Light Theme" : "Dark Theme";
    localStorage.setItem("3dw_theme", isDark ? "dark" : "light");
  });
  if (localStorage.getItem("3dw_theme") === "dark") {
    document.body.classList.add("dark");
    elements.themeToggle.textContent = "Light Theme";
  }

  $("btnPageBreak").addEventListener("click", () => insertAtCaret("[PAGE BREAK]"));
  $("btnPause").addEventListener("click", () => {
    const val = prompt("Leave blank for M0 stop (machine pauses until Resume), or enter seconds (e.g. 5) for G4 P5:", "");
    if (val === null) return;
    const trimmed = val.trim();
    insertAtCaret(trimmed ? `[PAUSE ${trimmed}]` : "[PAUSE]");
  });

  $("btnToggleFind").addEventListener("click", () => {
    $("findBar").classList.toggle("hidden");
    if (!$("findBar").classList.contains("hidden")) $("findQuery").focus();
  });

  function findMatch(forward) {
    const q = $("findQuery").value;
    const text = elements.inputText.value;
    if (!q) { $("findCount").textContent = ""; return; }
    const lowerQ = q.toLowerCase();
    const lowerT = text.toLowerCase();
    let idx = forward
      ? lowerT.indexOf(lowerQ, elements.inputText.selectionEnd)
      : lowerT.lastIndexOf(lowerQ, Math.max(0, elements.inputText.selectionStart - 1));
    if (idx < 0) idx = forward ? lowerT.indexOf(lowerQ) : lowerT.lastIndexOf(lowerQ);
    if (idx >= 0) {
      elements.inputText.focus();
      elements.inputText.setSelectionRange(idx, idx + q.length);
      $("findCount").textContent = "Found";
    } else {
      $("findCount").textContent = "0 matches";
    }
  }
  $("btnFindNext").addEventListener("click", () => findMatch(true));
  $("btnFindPrev").addEventListener("click", () => findMatch(false));

  elements.inputText.addEventListener("input", () => {
    importedTables = [];
    scheduleGenerate();
  });

  for (const id of ["pageW", "pageH", "marginL", "marginR", "marginT", "marginB", "lineGap", "ruledPitch", "letterSpacing", "seed", "penUp", "penDown", "penWait", "pauseCmd", "breakCmd", "travelSpeed", "drawSpeed", "invX", "invY", "swapXY", "allowNeg", "dryRun", "singleFileM0", "drawTables", "drawEquations"]) {
    $(id).addEventListener("input", scheduleGenerate);
    $(id).addEventListener("change", scheduleGenerate);
  }
  elements.fontScale.addEventListener("input", scheduleGenerate);
  elements.variation.addEventListener("input", () => {
    elements.variationReadout.textContent = `${elements.variation.value}%`;
    scheduleGenerate();
  });

  elements.pageSizeSelect.addEventListener("change", () => {
    const v = elements.pageSizeSelect.value;
    if (v === "custom") return;
    const [w, h] = v.split("x");
    $("pageW").value = w;
    $("pageH").value = h;
    scheduleGenerate();
  });

  $("btnSavePreset").addEventListener("click", () => {
    const name = prompt("Save preset name:", elements.presetSelect.value || "My Book Layout");
    if (!name || !name.trim()) return;
    const p = getRequestPayload();
    p.presetName = name.trim();
    const saved = JSON.parse(localStorage.getItem("3dw_custom_presets") || "[]").filter((x) => x.presetName !== p.presetName);
    saved.push(p);
    localStorage.setItem("3dw_custom_presets", JSON.stringify(saved));
    populatePresets();
    elements.presetSelect.value = p.presetName;
  });

  elements.btnPrevPage.addEventListener("click", () => { pageIndex--; renderPreviewPage(); });
  elements.btnNextPage.addEventListener("click", () => { pageIndex++; renderPreviewPage(); });

  document.querySelectorAll(".tab").forEach((btn) => {
    btn.addEventListener("click", () => {
      document.querySelectorAll(".tab").forEach((b) => b.classList.remove("active"));
      document.querySelectorAll(".tab-pane").forEach((p) => p.classList.remove("active"));
      btn.classList.add("active");
      $("pane-" + btn.dataset.tab).classList.add("active");
    });
  });

  elements.simScrubber.addEventListener("input", renderSimulator);
  elements.simShowTravel.addEventListener("change", renderSimulator);
  elements.btnSimReset.addEventListener("click", () => {
    clearInterval(simTimer); simTimer = null; elements.btnSimPlay.textContent = "Play";
    elements.simScrubber.value = 0; renderSimulator();
  });
  elements.btnSimPlay.addEventListener("click", () => {
    if (simTimer) {
      clearInterval(simTimer); simTimer = null; elements.btnSimPlay.textContent = "Play";
      return;
    }
    const max = parseInt(elements.simScrubber.max, 10) || 0;
    if (parseInt(elements.simScrubber.value, 10) >= max) elements.simScrubber.value = 0;
    elements.btnSimPlay.textContent = "Pause";
    const step = Math.max(1, Math.floor(max / 180));
    simTimer = setInterval(() => {
      const next = parseInt(elements.simScrubber.value, 10) + step;
      if (next >= max) {
        elements.simScrubber.value = max;
        renderSimulator();
        clearInterval(simTimer); simTimer = null; elements.btnSimPlay.textContent = "Play";
      } else {
        elements.simScrubber.value = next;
        renderSimulator();
      }
    }, 33);
  });

  $("btnCopyGCode").addEventListener("click", async () => {
    await navigator.clipboard.writeText(elements.gcodeOutput.value);
    elements.statusCenter.textContent = "Copied G-code to clipboard.";
  });

  elements.fileUpload.addEventListener("change", async () => {
    const file = elements.fileUpload.files[0];
    if (!file) return;
    const fd = new FormData();
    fd.append("file", file);
    elements.statusCenter.textContent = `Importing ${file.name}...`;
    const resp = await fetch("/api/import", { method: "POST", body: fd });
    const data = await resp.json();
    if (!data.success) {
      elements.statusCenter.textContent = `Import failed: ${data.message}`;
      return;
    }
    elements.inputText.value = data.extractedText || "";
    importedTables = data.tables || [];
    elements.statusCenter.textContent = `Imported ${file.name}.`;
    generateNow();
  });

  $("btnDownloadGCode").addEventListener("click", async () => {
    const req = getRequestPayload();
    const resp = await fetch("/api/download-gcode", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(req),
    });
    if (!resp.ok) {
      const err = await resp.json().catch(() => ({}));
      elements.statusCenter.textContent = `Download error: ${err.error || resp.statusText}`;
      return;
    }
    const blob = await resp.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = blob.type.includes("zip") ? "3dwriter_pages.zip" : "3dwriter_output.gcode";
    a.click();
    URL.revokeObjectURL(url);
    elements.statusCenter.textContent = `Downloaded ${a.download}`;
  });

  async function runCalibration(mode) {
    const payload = { ...getRequestPayload(), mode };
    const resp = await fetch("/api/calibration", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload),
    });
    const data = await resp.json();
    applyResult(data);
    if (data.success) {
      elements.statusCenter.textContent = `${mode === "pause-break" ? "Pause/Break" : "Page"} calibration ready. Download or inspect in Simulator/G-Code tab.`;
    }
  }
  $("btnCalPage").addEventListener("click", () => runCalibration("page"));
  $("btnCalPause").addEventListener("click", () => runCalibration("pause-break"));

  async function runHome(mode) {
    const resp = await fetch("/api/home", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ ...getRequestPayload(), mode }),
    });
    const data = await resp.json();
    if (!data.success) return;
    elements.gcodeOutput.value = data.gcode;
    elements.gcodeLineCount.textContent = `${data.gcode.split("\n").length} lines`;
    const blob = new Blob([data.gcode], { type: "text/plain;charset=us-ascii" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = data.filename;
    a.click();
    URL.revokeObjectURL(url);
    elements.statusCenter.textContent = `${mode === "reset" ? "Reset Home (G0 X0 Y0 + G92.1)" : "Set Home (G92 X0 Y0)"} downloaded as ${data.filename}.`;
  }
  $("btnSetHome").addEventListener("click", () => runHome("set"));
  $("btnResetHome").addEventListener("click", () => runHome("reset"));

  // Initial load
  async function init() {
    const [fontsResp, presetsResp] = await Promise.all([fetch("/api/fonts"), fetch("/api/presets")]);
    allFonts = await fontsResp.json();
    const pData = await presetsResp.json();
    presets = pData.presets || [];
    if (pData.profile) {
      $("penUp").value = pData.profile.penUpCommand || "M3 S300";
      $("penDown").value = pData.profile.penDownCommand || "M3 S650";
      $("penWait").value = pData.profile.penMoveWaitSeconds ?? 0.3;
      $("pauseCmd").value = pData.profile.pauseCommand || "M0";
      $("breakCmd").value = pData.profile.pageBreakCommand || "M0";
    }
    populatePresets();
    renderFontDropdown();
    await generateNow();
  }

  init();
})();
