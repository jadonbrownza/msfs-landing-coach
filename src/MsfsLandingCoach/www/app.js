const state = { view: "approach", data: null, choice: null, world: null, countries: [], continents: [], filtersReady: false, pickerOpen: null, clearKeyAfterSave: false, shownReportKey: "", historyKey: "", reviewAirport: "", sidebarWidth: 232, sidebarCollapsed: false, sidebarDragging: false, sidebarReady: false, sizeDirty: false, scoreMinDirty: false, settingsDirty: { continent: false, country: false, daylight: false, model: false, matchGlide: false, showMfdRoute: false, continuationMode: false, celebrationSound: false } };
const $ = (id) => document.getElementById(id);
const bootStarted = performance.now();
let bootFrame = 0;
let bootDone = false;
let bootClosing = false;
const bootPlane = new Image();
bootPlane.src = "boot-aircraft.png";

function send(cmd, extra) {
  const message = Object.assign({ cmd }, extra || {});
  if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage(message);
}

function bankText(bankDeg) {
  const amount = Math.abs(Number(bankDeg) || 0);
  if (amount < 0.05) return "level";
  return `${amount.toFixed(1)}° ${Number(bankDeg) < 0 ? "right" : "left"} wing down`;
}

document.querySelectorAll(".nav").forEach((button) => {
  button.onclick = () => show(button.dataset.view);
});
$("historyList").addEventListener("click", (event) => {
  const row = event.target.closest(".history-row");
  if (!row || !$("historyList").contains(row)) return;
  openHistoryRow(Number(row.dataset.id));
});

function show(view) {
  state.view = view;
  document.querySelectorAll(".nav").forEach((b) => b.classList.toggle("active", b.dataset.view === view));
  document.querySelectorAll(".view").forEach((el) => el.classList.toggle("active", el.id === view));
  if (view === "approach") requestAnimationFrame(drawMap);
  if (view === "landing") requestAnimationFrame(drawReport);
  if (view === "boards") renderBoards(state.data);
}

$("airport").addEventListener("input", () => {
  const query = $("airport").value.trim();
  state.choice = null;
  $("airportConfirm").hidden = true;
  if (query.length < 2) {
    $("searchResults").innerHTML = "";
    return;
  }
  send("search", { query });
  if (!(window.chrome && window.chrome.webview)) showDemoSearch(query);
});
$("load").onclick = () => {
  if (!state.choice) return;
  setPageLoading(true, "Loading " + (state.choice.name || state.choice.ident));
  send("load", { airport: state.choice.ident });
  $("airportConfirm").hidden = true;
  if (!(window.chrome && window.chrome.webview)) demoLoad();
};
$("proper").onclick = () => send("defaults", values());
$("random").onclick = () => send("random", values());
$("place").onclick = () => {
  setPageLoading(true, "Loading scenery");
  send("place", values());
  if (!(window.chrome && window.chrome.webview)) demoLoad();
};
$("resume").onclick = () => send("resume");
$("pageLoadFly").onclick = () => send("resume");
$("reset").onclick = () => {
  setPageLoading(true, "Loading scenery");
  send("place", values());
  if (!(window.chrome && window.chrome.webview)) demoLoad();
};
$("redo").onclick = () => {
  setPageLoading(true, "Loading scenery");
  send("redo");
  if (!(window.chrome && window.chrome.webview)) demoLoad();
};
$("next").onclick = () => {
  if (state.data && state.data.confirmNext) $("skipConfirm").hidden = false;
  else startNextAirport(false);
};
$("configureFilters").onclick = () => show("settings");
$("skipCancel").onclick = () => { $("skipConfirm").hidden = true; };
$("skipOk").onclick = () => {
  $("skipConfirm").hidden = true;
  startNextAirport(true);
};
$("saveSettings").onclick = () => {
  if ($("apiKey").value.trim()) state.clearKeyAfterSave = true;
  state.sizeDirty = true;
  Object.keys(state.settingsDirty).forEach((name) => { state.settingsDirty[name] = true; });
  state.scoreMinDirty = true;
  send("settings", settingsValues());
  rememberSizeLocally();
};
$("saveKey").onclick = () => {
  const saved = !!(state.data && state.data.settings && state.data.settings.hasOpenAiKey);
  if (!$("apiKey").value.trim()) {
    renderKeyStatus(saved);
    if (!saved) $("keyStatus").textContent = "Paste a key first.";
    return;
  }
  state.clearKeyAfterSave = true;
  send("settings", settingsValues());
  if (!(window.chrome && window.chrome.webview) && state.data) {
    state.data.status = "OpenAI key saved.";
    state.data.settings.hasOpenAiKey = true;
    window.coachUpdate(state.data);
  }
};
$("apiKey").addEventListener("input", () => {
  renderKeyStatus(state.data && state.data.settings && state.data.settings.hasOpenAiKey);
});
$("loadModels").onclick = () => send("models", { key: $("apiKey").value });
$("testKey").onclick = () => {
  $("keyTest").textContent = "Testing the key...";
  $("keyTest").className = "muted";
  send("testKey", { key: $("apiKey").value });
  if (!(window.chrome && window.chrome.webview)) {
    $("keyTest").textContent = "Open the desktop app to test the key.";
  }
};
$("openKeys").onclick = () => {
  if (window.chrome && window.chrome.webview) send("openKeys");
  else window.open("https://platform.openai.com/api-keys", "_blank");
};
$("openAiSettings").onclick = () => show("settings");
document.querySelectorAll(".bk-credit").forEach((link) => {
  link.addEventListener("click", (event) => {
    event.preventDefault();
    if (window.chrome && window.chrome.webview) send("openSite");
    else window.open("https://brownkapitaal.com", "_blank");
  });
});
bindPicker("continent");
bindPicker("country");
bindSizePicker();
renderSizeButton();
document.addEventListener("click", (event) => {
  if (!event.target.closest(".picker")) closePickers();
});
$("installPanel").onclick = () => send("panel");
$("signInGoogle").onclick = () => send("signIn", { provider: "google" });
$("signInMicrosoft").onclick = () => send("signIn", { provider: "microsoft" });
$("signOut").onclick = () => send("signOut");
$("saveCallsign").onclick = () => send("saveCallsign", { callsign: $("callsign").value });
$("deleteAccount").onclick = () => {
  if (confirm("Delete this leaderboard account, public rows, and stored recordings? Local History on this PC stays.")) send("deleteAccount");
};
$("loadBoard").onclick = () => send("loadBoard", { airport: $("boardAirport").value, family: $("boardFamily").value });
$("openPublicBoard").onclick = () => send("openPublicBoard");
$("submitLanding").onclick = () => {
  const submit = state.data && state.data.submit ? state.data.submit : {};
  if (!submit.signedIn || !submit.hasCallsign) {
    show("settings");
    return;
  }
  send("submitLanding", { id: submit.landingId });
};
$("boardAirport").addEventListener("input", () => {
  const query = $("boardAirport").value.trim();
  if (query.length < 2) {
    $("boardSearchResults").innerHTML = "";
    return;
  }
  send("search", { query });
});
$("boardSearchResults").addEventListener("click", (event) => {
  const row = event.target.closest("[data-ident]");
  if (!row) return;
  $("boardAirport").value = row.dataset.ident;
  $("boardSearchResults").innerHTML = "";
  send("loadBoard", { airport: row.dataset.ident, family: $("boardFamily").value });
});
$("boardFamily").onchange = () => send("loadBoard", { airport: $("boardAirport").value, family: $("boardFamily").value });
$("boardRows").addEventListener("click", (event) => {
  const row = event.target.closest("tr[data-id]");
  if (!row) return;
  send("openBoardEntry", { airport: $("boardAirport").value, id: row.dataset.id });
  show("landing");
});
["distance", "height", "pattern"].forEach((id) => {
  $(id).addEventListener("change", () => {
    if (id === "distance" || id === "pattern") applyMatchedHeight();
    previewApproach();
  });
  $(id).addEventListener("input", () => {
    if (id === "height") setMatchGlide(false);
    if (id === "distance") applyMatchedHeight();
    renderGlideGuide();
  });
});
$("scoreNum").onclick = () => {
  const report = state.data && state.data.report;
  if (report && passedLanding(report, state.data)) playReveal(report);
};
$("matchGlide").onchange = () => {
  state.settingsDirty.matchGlide = true;
  setMatchGlide($("matchGlide").checked);
  applyMatchedHeight();
  previewApproach();
  send("settings", settingsValues());
};
$("matchGlideSetting").onchange = () => {
  state.settingsDirty.matchGlide = true;
  setMatchGlide($("matchGlideSetting").checked);
  applyMatchedHeight();
  previewApproach();
  send("settings", settingsValues());
};
$("mfdRouteSetting").onchange = () => {
  state.settingsDirty.showMfdRoute = true;
  send("settings", settingsValues());
};
$("continuationSetting").onchange = () => {
  state.settingsDirty.continuationMode = true;
  send("settings", settingsValues());
};
$("celebrationSoundSetting").onchange = () => {
  state.settingsDirty.celebrationSound = true;
  send("settings", settingsValues());
};
document.addEventListener("pointerdown", unlockCelebrateAudio);
$("daylight").onchange = () => {
  state.settingsDirty.daylight = true;
  send("settings", settingsValues());
};
$("model").addEventListener("input", () => {
  state.settingsDirty.model = true;
});
$("model").addEventListener("change", () => {
  state.settingsDirty.model = true;
  send("settings", settingsValues());
});
$("surprises").onchange = () => previewApproach();
$("scoreMin").addEventListener("input", () => {
  state.scoreMinDirty = true;
});
$("scoreMin").addEventListener("change", () => {
  state.scoreMinDirty = true;
  $("scoreMin").value = String(clampScore($("scoreMin").value, 90));
  send("settings", settingsValues());
});
if (window.chrome && window.chrome.webview) {
  document.body.classList.add("has-titlebar");
  $("titlebar").hidden = false;
  $("titleDrag").onmousedown = (event) => { if (event.button === 0) send("windowDrag"); };
  $("titleDrag").ondblclick = () => send("windowMax");
  $("winMin").onclick = () => send("windowMin");
  $("winMax").onclick = () => send("windowMax");
  $("winClose").onclick = () => send("windowClose");
} else {
  $("titlebar").hidden = true;
}

function values() {
  return {
    airport: $("airport").value,
    pattern: $("pattern").value,
    distance: Number($("distance").value),
    height: Number($("height").value),
    surprises: $("surprises").checked
  };
}

function clampScore(value, fallback) {
  const number = Number(value);
  if (!Number.isFinite(number)) return fallback;
  return Math.max(0, Math.min(100, Math.round(number)));
}

function syncScoreField(id, saved) {
  const field = $(id);
  const dirtyKey = id + "Dirty";
  if (document.activeElement === field || state[dirtyKey]) {
    if (Number(field.value) === Number(saved) && document.activeElement !== field) state[dirtyKey] = false;
    return;
  }
  field.value = saved;
}

function settingHeld(name, field) {
  return !!(state.settingsDirty[name] || (field && document.activeElement === field));
}

function clearSettingIfSaved(name, current, saved, field) {
  if (state.settingsDirty[name] && String(current) === String(saved ?? "") && document.activeElement !== field) {
    state.settingsDirty[name] = false;
  }
}

function syncSettingValue(name, field, saved) {
  const value = saved ?? "";
  if (settingHeld(name, field)) {
    clearSettingIfSaved(name, field.value, value, field);
    return;
  }
  field.value = value;
}

function syncSettingChecked(name, field, saved) {
  const value = !!saved;
  if (settingHeld(name, field)) {
    clearSettingIfSaved(name, field.checked, value, field);
    return;
  }
  field.checked = value;
}

function settingsValues() {
  return {
    scoreMin: clampScore($("scoreMin").value, 90),
    scoreMax: 100,
    continent: $("continent").value,
    country: $("country").value,
    size: $("size").value,
    daylight: $("daylight").value,
    key: $("apiKey").value,
    model: $("model").value,
    surprises: $("surprises").checked,
    pattern: $("pattern").value,
    matchGlideHeight: $("matchGlide").checked,
    showMfdRoute: $("mfdRouteSetting").checked,
    continuationMode: $("continuationSetting").checked,
    celebrationSound: $("celebrationSoundSetting").checked
  };
}

function setPageLoading(on, text) {
  const overlay = $("pageLoad");
  if (!overlay) return;
  overlay.hidden = !on;
  if (text) $("pageLoadText").textContent = text;
  const ready = !!(state.data && state.data.canPlace);
  const canFly = !!(state.data && state.data.canResume);
  $("next").disabled = !!on || !(state.data && state.data.canNext);
  if ($("resume")) $("resume").disabled = !canFly;
  if ($("pageLoadFly")) $("pageLoadFly").hidden = !on || !canFly;
  if ($("place")) $("place").disabled = !!on || !ready;
  if ($("reset")) $("reset").disabled = !!on || !ready;
  if ($("load")) $("load").disabled = !!on || !ready;
}

function startNextAirport(confirmed) {
  show("approach");
  setPageLoading(true, "Loading a random airport");
  send("next", Object.assign(values(), confirmed ? { confirmed: true } : {}));
  if (!(window.chrome && window.chrome.webview)) demoLoad();
}

function renderApproachSetup(data) {
  const setup = $("approachSetup");
  if (setup) setup.hidden = !(data && data.airport);
}

function demoLoad() {
  window.setTimeout(() => {
    if (state.data && !state.data.airport) {
      const loaded = demoAirportState();
      state.data.airport = loaded.airport;
      state.data.airportPlace = loaded.airportPlace;
      state.data.atis = loaded.atis;
      state.data.setup = loaded.setup;
      state.data.runwayReason = loaded.runwayReason;
      window.coachUpdate(state.data);
    }
    setPageLoading(false);
  }, 700);
}

window.coachUpdate = function (data) {
  state.data = data;
  const scenery = String(data.loadingText || "").toLowerCase().includes("scenery");
  const gradingReport = !!data.grading && !(data.settings && data.settings.continuationMode);
  if (gradingReport) {
    show("landing");
    setPageLoading(true, "Grading the landing…");
  } else {
    setPageLoading(!!data.loading && !(data.gameOverlay && scenery), data.loadingText || "Loading a random airport");
  }
  $("conn").textContent = data.status || "";
  if (data.airport && /Review the approach/.test(data.status || "") && state.reviewAirport !== data.airport.ident) {
    state.reviewAirport = data.airport.ident;
    show("approach");
  }
  $("footer").className = "footer " + (data.connected ? "online" : data.status && data.status.toLowerCase().includes("closed") ? "offline" : "waiting");
  $("footerAircraft").textContent = data.aircraft && data.aircraft.title ? `Aircraft: ${data.aircraft.title}` : "Aircraft: not loaded";
  $("footerAirport").textContent = data.airport ? `${data.airport.ident}${data.setup && data.setup.runwayIdent ? " · runway " + data.setup.runwayIdent : ""}` : "";
  $("footerAccount").textContent = data.account && data.account.callsign ? data.account.callsign : (data.account && data.account.signedIn ? "Signed in" : "");
  $("footerUpdate").textContent = data.updateStatus || "";
  renderApproachSetup(data);
  if ($("winMax")) $("winMax").textContent = data.maximized ? "❐" : "□";
  renderAircraft(data.aircraft);
  if (data.patterns && $("pattern").options.length === 0) {
    data.patterns.forEach((name) => {
      const option = document.createElement("option");
      option.value = name;
      option.textContent = startLabel(name);
      $("pattern").appendChild(option);
    });
  }
  if (!state.choice) renderSearch(data.searchResults || []);
  if (data.setup) {
    if (!$("airport").matches(":focus") && state.choice) $("airport").value = state.choice.name || data.setup.airportIdent;
    if (!$("pattern").matches(":focus")) $("pattern").value = data.setup.pattern || "Straight-in";
    if (!$("distance").matches(":focus")) $("distance").value = data.setup.distanceNm;
    if (!$("height").matches(":focus")) $("height").value = data.setup.heightAboveRunwayFt;
    const fuelPercent = data.aircraft && data.aircraft.fuelPercent;
    $("msl").innerHTML = [
      ["Above runway", `${data.setup.heightAboveRunwayFt} ft`],
      ["Sea level", `${data.setup.seaLevelAltitudeFt} ft`],
      ["Speed", `${data.setup.airspeedKt} kt`],
      ["Heading", `${data.setup.headingTrueDeg}°`],
      ...(fuelPercent ? [["Fuel", `${fuelPercent}%`]] : [])
    ].map(([label, value]) => `<div class="stat"><span>${label}</span><b>${value}</b></div>`).join("");
    $("brief").textContent = fuelPercent
      ? `${data.setup.patternBrief || ""} Landing fuel is ${fuelPercent}%, a typical arrival load rather than full tanks.`
      : (data.setup.patternBrief || "");
    renderLegs(data.setup);
    $("runwayReason").textContent = data.runwayReason || "";
  }
  renderGlideGuide();
  $("next").disabled = !!data.loading || !data.canNext;
  $("place").disabled = !!data.loading || !data.canPlace;
  $("reset").disabled = !!data.loading || !data.canPlace;
  $("load").disabled = !!data.loading || !data.canPlace;
  if (data.askSkip) $("skipConfirm").hidden = false;
  $("resume").disabled = !data.canResume;
  if ($("pageLoadFly")) $("pageLoadFly").hidden = !data.loading || !data.canResume;
  $("surprises").checked = !!data.surprises;
  if ($("pauseHint") && data.pauseHint) $("pauseHint").textContent = data.pauseHint;
  if (data.filterOptions) fillFilters(data.filterOptions);
  if (data.settings && data.settings.sidebarWidth != null && !state.sidebarDragging) {
    applySidebar(data.settings.sidebarWidth, data.settings.sidebarCollapsed, false);
  }
  if (data.settings) {
    syncScoreField("scoreMin", data.settings.scoreMinimum);
    const continentHeld = settingHeld("continent") || settingHeld("country") || !!state.pickerOpen;
    if (!continentHeld) {
      $("continent").value = data.settings.continent || "";
      fillCountries($("continent").value, data.settings.country || "");
      renderContinentButton();
    } else {
      clearSettingIfSaved("continent", $("continent").value, data.settings.continent || "", null);
      clearSettingIfSaved("country", $("country").value, data.settings.country || "", null);
    }
    const savedSize = data.settings.airportSize || "";
    if (state.sizeDirty && savedSize === ($("size").value || "")) state.sizeDirty = false;
    if (state.pickerOpen !== "size" && !state.sizeDirty) {
      $("size").value = savedSize;
      renderSizeButton();
    }
    syncSettingValue("daylight", $("daylight"), data.settings.daylight || "");
    syncSettingValue("model", $("model"), data.settings.openAiModel || "gpt-4.1-mini");
    const match = data.settings.matchGlideHeight !== false;
    if (settingHeld("matchGlide", $("matchGlide")) || settingHeld("matchGlide", $("matchGlideSetting"))) {
      clearSettingIfSaved("matchGlide", $("matchGlideSetting").checked, match, document.activeElement);
    } else {
      $("matchGlide").checked = match;
      $("matchGlideSetting").checked = match;
    }
    syncSettingChecked("showMfdRoute", $("mfdRouteSetting"), data.settings.showMfdRoute);
    syncSettingChecked("continuationMode", $("continuationSetting"), data.settings.continuationMode);
    syncSettingChecked("celebrationSound", $("celebrationSoundSetting"), data.settings.celebrationSound !== false);
    if (state.clearKeyAfterSave && data.settings.hasOpenAiKey) {
      $("apiKey").value = "";
      state.clearKeyAfterSave = false;
    }
    renderKeyStatus(!!data.settings.hasOpenAiKey);
  }
  if (data.keyTest) {
    $("keyTest").textContent = data.keyTest;
    $("keyTest").className = data.keyTest === "Key works." ? "key-status saved" : data.keyTest.indexOf("failed") >= 0 || data.keyTest.indexOf("Paste") >= 0 ? "key-status pending" : "muted";
  }
  renderHistory(data.history || []);
  renderAccount(data);
  renderBoards(data);
  renderSubmit(data);
  if (data.report) {
    renderReport(data.report, data.celebrate && !(data.settings && data.settings.continuationMode), data);
    const reportKey = [data.report.airport, data.report.runway, data.report.score, Math.round(data.report.touchdownDistanceFt || 0)].join("|");
    if (state.shownReportKey !== reportKey) {
      state.shownReportKey = reportKey;
      if (!(data.settings && data.settings.continuationMode) && !(data.celebrate && passedLanding(data.report, data))) show("landing");
    }
  }
  if (gradingReport) $("landingMeta").textContent = "Grading the landing…";
  drawMap();
  finishBoot();
};

function startBoot() {
  const canvas = $("bootCanvas");
  if (!canvas) return;
  cancelAnimationFrame(bootFrame);
  const draw = (now) => {
    if (bootDone) return;
    drawBoot(canvas, now);
    bootFrame = requestAnimationFrame(draw);
  };
  bootFrame = requestAnimationFrame(draw);
}

function finishBoot() {
  if (bootClosing || !$("boot")) return;
  bootClosing = true;
  const wait = Math.max(0, 1200 - (performance.now() - bootStarted));
  setTimeout(() => {
    $("boot").classList.add("done");
    setTimeout(() => {
      bootDone = true;
      $("boot").hidden = true;
      cancelAnimationFrame(bootFrame);
    }, 460);
  }, wait);
}

function drawBoot(canvas, now) {
  const width = canvas.clientWidth || window.innerWidth;
  const height = canvas.clientHeight || window.innerHeight;
  const dpr = window.devicePixelRatio || 1;
  const pixelW = Math.round(width * dpr);
  const pixelH = Math.round(height * dpr);
  if (canvas.width !== pixelW || canvas.height !== pixelH) {
    canvas.width = pixelW;
    canvas.height = pixelH;
  }
  const ctx = canvas.getContext("2d");
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  const horizon = height * 0.32;
  const sky = ctx.createLinearGradient(0, 0, 0, horizon);
  sky.addColorStop(0, "#163e6e");
  sky.addColorStop(0.55, "#3d78ad");
  sky.addColorStop(1, "#9ec4e0");
  ctx.fillStyle = sky;
  ctx.fillRect(0, 0, width, horizon + 2);

  const ground = ctx.createLinearGradient(0, horizon, 0, height);
  ground.addColorStop(0, "#1a222c");
  ground.addColorStop(1, "#10141a");
  ctx.fillStyle = ground;
  ctx.fillRect(0, horizon, width, height - horizon);

  const near = height + 8;
  const farHalf = Math.max(36, width * 0.07);
  const nearHalf = width * 0.48;
  const cx = width / 2;
  const top = horizon + 6;

  ctx.beginPath();
  ctx.moveTo(cx - farHalf, top);
  ctx.lineTo(cx + farHalf, top);
  ctx.lineTo(cx + nearHalf, near);
  ctx.lineTo(cx - nearHalf, near);
  ctx.closePath();
  const asphalt = ctx.createLinearGradient(0, top, 0, near);
  asphalt.addColorStop(0, "#1a222c");
  asphalt.addColorStop(0.16, "#3a424c");
  asphalt.addColorStop(1, "#232a32");
  ctx.fillStyle = asphalt;
  ctx.fill();

  const edge = ctx.createLinearGradient(0, top, 0, near);
  edge.addColorStop(0, "rgba(244, 247, 250, 0)");
  edge.addColorStop(0.18, "rgba(244, 247, 250, 0.9)");
  edge.addColorStop(1, "rgba(244, 247, 250, 0.9)");
  ctx.strokeStyle = edge;
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  ctx.moveTo(cx - farHalf + 4, top);
  ctx.lineTo(cx - nearHalf + 14, near);
  ctx.moveTo(cx + farHalf - 4, top);
  ctx.lineTo(cx + nearHalf - 14, near);
  ctx.stroke();

  const travel = (now / 1500) % 1;
  for (let i = 0; i < 12; i++) {
    const t = (i / 12 + travel) % 1;
    const depth = Math.pow(t, 1.7);
    const y = top + depth * (near - top);
    const markW = 2.5 + depth * 10;
    const markH = 7 + depth * 36;
    ctx.fillStyle = `rgba(244, 247, 250, ${0.92 * distanceFade(depth)})`;
    ctx.fillRect(cx - markW / 2, y, markW, markH);
  }

  for (let i = 0; i < 11; i++) {
    const t = (i / 11 + travel) % 1;
    const depth = Math.pow(t, 1.7);
    const y = top + depth * (near - top);
    const half = farHalf + (nearHalf - farHalf) * depth;
    const fade = distanceFade(depth);
    if (fade <= 0.02) continue;
    ctx.globalAlpha = fade;
    drawRunwayLight(ctx, cx - half - 6, y, 1.8 + depth * 3.2);
    drawRunwayLight(ctx, cx + half + 6, y, 1.8 + depth * 3.2);
    ctx.globalAlpha = 1;
  }

  const hazeEnd = top + (near - top) * 0.22;
  const haze = ctx.createLinearGradient(0, horizon, 0, hazeEnd);
  haze.addColorStop(0, "rgba(26, 34, 44, 0.92)");
  haze.addColorStop(0.4, "rgba(26, 34, 44, 0.38)");
  haze.addColorStop(1, "rgba(26, 34, 44, 0)");
  ctx.fillStyle = haze;
  ctx.fillRect(0, horizon, width, hazeEnd - horizon);

  if (bootPlane.complete && bootPlane.naturalWidth) {
    const planeW = Math.min(width * 0.58, 720);
    const planeH = planeW * (bootPlane.naturalHeight / bootPlane.naturalWidth);
    const bob = Math.sin(now / 480) * 1.1;
    const planeX = cx - planeW / 2;
    const planeY = height - planeH - 10 + bob;
    ctx.fillStyle = "rgba(0, 0, 0, 0.28)";
    ctx.beginPath();
    ctx.ellipse(cx, planeY + planeH - 8, planeW * 0.28, 10, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.drawImage(bootPlane, planeX, planeY, planeW, planeH);
  }

  const vignette = ctx.createRadialGradient(cx, height * 0.55, height * 0.2, cx, height * 0.55, height * 0.78);
  vignette.addColorStop(0, "rgba(0, 0, 0, 0)");
  vignette.addColorStop(1, "rgba(6, 10, 14, 0.38)");
  ctx.fillStyle = vignette;
  ctx.fillRect(0, 0, width, height);
}

function distanceFade(depth) {
  return Math.min(1, Math.max(0, (depth - 0.02) / 0.2));
}

function drawRunwayLight(ctx, x, y, radius) {
  const glow = ctx.createRadialGradient(x, y, 0, x, y, radius * 3.4);
  glow.addColorStop(0, "rgba(255, 236, 186, 0.95)");
  glow.addColorStop(0.35, "rgba(215, 164, 65, 0.45)");
  glow.addColorStop(1, "rgba(215, 164, 65, 0)");
  ctx.fillStyle = glow;
  ctx.beginPath();
  ctx.arc(x, y, radius * 3.4, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = "#fff6dc";
  ctx.beginPath();
  ctx.arc(x, y, radius, 0, Math.PI * 2);
  ctx.fill();
}

function fillFilters(options) {
  const incoming = (options.countries || []).length;
  if (state.filtersReady && incoming <= state.countries.length) return;
  state.continents = options.continents || [];
  state.countries = options.countries || [];
  state.filtersReady = true;
  renderContinentButton();
  fillCountries($("continent").value, $("country").value);
}

function fillCountries(continent, selected) {
  const current = selected || $("country").value;
  const allowed = (state.countries || []).filter((item) => !continent || item.continent === continent);
  $("country").value = allowed.some((item) => item.code === current) ? current : "";
  renderCountryButton();
  if (state.pickerOpen === "country") renderCountryList($("countrySearch").value);
}

function bindPicker(kind) {
  $(`${kind}Button`).onclick = (event) => {
    event.stopPropagation();
    const open = state.pickerOpen === kind;
    closePickers();
    if (open) return;
    state.pickerOpen = kind;
    $(`${kind}Panel`).hidden = false;
    $(`${kind}Search`).value = "";
    if (kind === "continent") renderContinentList("");
    else renderCountryList("");
    $(`${kind}Search`).focus();
  };
  $(`${kind}Search`).oninput = () => {
    if (kind === "continent") renderContinentList($(`${kind}Search`).value);
    else renderCountryList($(`${kind}Search`).value);
  };
  $(`${kind}Search`).onclick = (event) => event.stopPropagation();
}

function closePickers() {
  const closingSize = state.pickerOpen === "size";
  state.pickerOpen = null;
  $("continentPanel").hidden = true;
  $("countryPanel").hidden = true;
  $("sizePanel").hidden = true;
  if (closingSize) commitSize();
}

const sizeChoices = [
  { code: "international", name: "International", note: "Large airports" },
  { code: "regional", name: "Regional", note: "Medium airports" },
  { code: "local", name: "Local", note: "Small strips" }
];

function storedSizes() {
  return ($("size").value || "").split(",").map((item) => item.trim()).filter(Boolean);
}

function selectedSizes() {
  const stored = storedSizes();
  return stored.length ? stored : sizeChoices.map((item) => item.code);
}

function setSizes(codes) {
  const next = sizeChoices.map((item) => item.code).filter((code) => codes.includes(code));
  $("size").value = next.length === 0 || next.length === sizeChoices.length ? "" : next.join(",");
  state.sizeDirty = true;
  renderSizeButton();
  renderSizeList();
}

function rememberSizeLocally() {
  if (state.data && state.data.settings) state.data.settings.airportSize = $("size").value || "";
}

function commitSize() {
  const saved = state.data && state.data.settings ? (state.data.settings.airportSize || "") : "";
  const current = $("size").value || "";
  if (current === saved) {
    state.sizeDirty = false;
    return;
  }
  state.sizeDirty = true;
  rememberSizeLocally();
  send("settings", settingsValues());
}

function sizeIcon(code) {
  if (code !== "any") return "";
  return `<span class="size-icon"><svg viewBox="0 0 28 18" aria-hidden="true"><rect x="2" y="12" width="6" height="3" rx="1" fill="#8b9aab"/><rect x="11" y="9" width="6" height="6" rx="1" fill="#7ec8e3"/><rect x="20" y="6" width="6" height="9" rx="1" fill="#e0b15a"/></svg></span>`;
}

function renderSizeButton() {
  const stored = storedSizes();
  if (!stored.length) {
    $("sizeButton").innerHTML = `${sizeIcon("any")}<span>Any size</span>`;
    return;
  }
  $("sizeButton").innerHTML = stored.map((code) => {
    const item = sizeChoices.find((choice) => choice.code === code);
    return `<span class="size-chip">${item ? item.name : code}</span>`;
  }).join("");
}

function renderSizeList() {
  const selected = selectedSizes();
  const anyOn = storedSizes().length === 0;
  const list = $("sizeList");
  list.innerHTML = "";
  const any = document.createElement("button");
  any.type = "button";
  any.className = anyOn ? "active" : "";
  any.innerHTML = `${sizeIcon("any")}<span>Any size</span>${anyOn ? `<span class="tick">Selected</span>` : ""}`;
  any.onclick = (event) => {
    event.stopPropagation();
    setSizes(sizeChoices.map((item) => item.code));
  };
  list.appendChild(any);
  sizeChoices.forEach((item) => {
    const on = selected.includes(item.code);
    const button = document.createElement("button");
    button.type = "button";
    button.className = on ? "active" : "";
    button.innerHTML = `<span>${item.name}</span><span class="tick">${on ? "Selected" : item.note}</span>`;
    button.onclick = (event) => {
      event.stopPropagation();
      const next = selected.includes(item.code) ? selected.filter((code) => code !== item.code) : selected.concat(item.code);
      setSizes(next);
    };
    list.appendChild(button);
  });
}

function bindSizePicker() {
  $("sizeButton").onclick = (event) => {
    event.stopPropagation();
    const open = state.pickerOpen === "size";
    closePickers();
    if (open) return;
    state.pickerOpen = "size";
    $("sizePanel").hidden = false;
    renderSizeList();
  };
}

function renderContinentButton() {
  const selected = state.continents.find((item) => item.code === $("continent").value);
  $("continentButton").textContent = selected ? selected.name : "Any continent";
}

function renderCountryButton() {
  const selected = state.countries.find((item) => item.code === $("country").value);
  $("countryButton").innerHTML = selected ? `${flagHtml(selected.code)}<span>${selected.name}</span>` : "Any country";
}

function renderContinentList(query) {
  const text = (query || "").trim().toLowerCase();
  const rows = [{ code: "", name: "Any continent" }, ...state.continents]
    .filter((item) => !text || item.name.toLowerCase().includes(text));
  renderPickerList("continentList", rows, $("continent").value, false, (code) => {
    $("continent").value = code;
    state.settingsDirty.continent = true;
    state.settingsDirty.country = true;
    renderContinentButton();
    fillCountries(code, "");
    closePickers();
    send("settings", settingsValues());
  });
}

function renderCountryList(query) {
  const text = (query || "").trim().toLowerCase();
  const continent = $("continent").value;
  const rows = [{ code: "", name: "Any country" }, ...state.countries.filter((item) => !continent || item.continent === continent)]
    .filter((item) => !text || item.name.toLowerCase().includes(text) || item.code.toLowerCase().includes(text));
  renderPickerList("countryList", rows, $("country").value, true, (code) => {
    $("country").value = code;
    state.settingsDirty.country = true;
    renderCountryButton();
    closePickers();
    send("settings", settingsValues());
  });
}

function renderPickerList(listId, rows, selected, withFlags, choose) {
  const list = $(listId);
  list.innerHTML = "";
  if (!rows.length) {
    list.innerHTML = `<div class="picker-empty">No matches</div>`;
    return;
  }
  rows.forEach((item) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = item.code === selected ? "active" : "";
    button.innerHTML = `${withFlags && item.code ? flagHtml(item.code) : ""}<span>${item.name}</span>`;
    button.onclick = (event) => {
      event.stopPropagation();
      choose(item.code);
    };
    list.appendChild(button);
  });
}

function flagHtml(code) {
  return `<img src="flags/${code.toLowerCase()}.png" alt="" onerror="this.remove()">`;
}

function renderAtis(atis) {
  const card = $("atis");
  if (!atis) {
    card.hidden = true;
    return;
  }
  card.hidden = false;
  $("atisSource").textContent = [atis.source, atis.observed].filter(Boolean).join(" · ");
  $("atisRaw").textContent = atis.raw || "No METAR text for this airport.";
  $("atisRaw").hidden = !atis.raw;
  const difficulty = $("atisDifficulty");
  difficulty.hidden = !atis.difficultyLabel;
  difficulty.className = `atis-difficulty${atis.difficulty ? " " + atis.difficulty : ""}`;
  difficulty.textContent = atis.difficultyLabel || "";
  const rows = [
    ["Wind", atis.wind, false, atis.windLevel],
    ["Visibility", atis.visibility, false, atis.visibilityLevel],
    ["Weather", atis.weather, false, atis.weatherLevel],
    ["Clouds", atis.clouds, false, atis.cloudsLevel],
    ["Temperature", atis.temperature, false, atis.temperatureLevel],
    ["QNH", atis.pressure],
    ["Flight category", atis.flightCategory, false, atis.flightCategoryLevel],
    ["Landing runway", atis.runway],
    ["Runway wind", atis.runwayWind, true, atis.runwayWindLevel],
    ["Why this runway", atis.runwayReason, true]
  ].filter((row) => row[1]);
  $("atisGrid").innerHTML = rows.map(([label, value, wide, level]) => `<div class="atis-item${wide ? " wide" : ""}${level ? " " + level : ""}"><span>${label}</span><b>${value}</b></div>`).join("");
  $("atisNote").hidden = !atis.note;
  $("atisNote").textContent = atis.note || "";
}

function placeText(place) {
  if (!place) return "";
  return [place.regionName || place.region, place.countryName || place.country, place.continentName || place.continent]
    .filter(Boolean)
    .join(" · ");
}

function renderPlace(el, place) {
  if (!el) return;
  const text = placeText(place);
  if (!place || !text) {
    el.hidden = true;
    el.innerHTML = "";
    return;
  }
  el.hidden = false;
  el.innerHTML = `${place.country ? flagHtml(place.country) : ""}<span>${text}</span>`;
}

function renderMapPlace(place) {
  renderPlace($("mapPlace"), place);
}

function renderLandingStart(report) {
  const el = $("landingStart");
  if (!el) return;
  const setup = report && report.setup;
  if (!setup || !setup.pattern) {
    el.hidden = true;
    el.textContent = "";
    return;
  }
  el.hidden = false;
  el.textContent = `Start: ${setup.pattern} · ${Number(setup.distanceNm).toFixed(2)} nm · ${Math.round(setup.heightAboveRunwayFt)} ft · heading ${Math.round(setup.headingTrueDeg)}° · ${Math.round(setup.airspeedKt)} kt`;
}

function renderLandingPlace(report, data) {
  const airportEl = $("landingAirport");
  const placeEl = $("landingPlace");
  if (!report) {
    if (airportEl) {
      airportEl.hidden = true;
      airportEl.textContent = "";
    }
    renderPlace(placeEl, null);
    return;
  }
  const place = data && data.reportPlace ? data.reportPlace : null;
  const name = (place && place.name) || report.airportName || "";
  if (airportEl) {
    airportEl.hidden = false;
    airportEl.textContent = name ? `${report.airport}  ${name}` : report.airport;
  }
  renderPlace(placeEl, place);
}

function openHistoryRow(id) {
  if (!id) return;
  send("history", { id });
  if (!(window.chrome && window.chrome.webview) && state.data && state.data.report) renderReport(state.data.report, false, state.data);
  show("landing");
}

function renderAccount(data) {
  const account = data && data.account ? data.account : {};
  $("signedOutAccount").hidden = !!account.signedIn;
  $("signedInAccount").hidden = !account.signedIn;
  $("accountCallsign").textContent = account.callsign || "Choose a callsign";
  $("accountProvider").textContent = account.provider ? "Signed in with " + account.provider : "";
  if (account.callsign && !$("callsign").matches(":focus")) $("callsign").value = account.callsign;
  $("accountStatus").textContent = account.status || "";
  if (account.privacy) $("privacyNotice").textContent = account.privacy;
  if (data && data.updateStatus) $("updateStatus").textContent = data.updateStatus;
}

function renderSubmit(data) {
  const submit = data && data.submit ? data.submit : {};
  const showBar = !!(data && data.report);
  $("submitBar").hidden = !showBar;
  if (!showBar) return;
  const button = $("submitLanding");
  if (submit.submittedId) button.textContent = "Submitted";
  else if (!submit.signedIn) button.textContent = "Sign in to submit";
  else if (!submit.hasCallsign) button.textContent = "Choose a callsign to submit";
  else button.textContent = "Submit to " + (submit.airport || "airport") + " board";
  button.disabled = !!submit.submittedId || submit.canSubmit === false;
  $("submitStatus").textContent = submit.status || (submit.canSubmit === false ? "This saved landing has no recording, so it cannot be submitted." : "");
}

function renderBoards(data) {
  if (!$("boardRows")) return;
  if (data && data.searchResults && state.view === "boards") {
    $("boardSearchResults").innerHTML = (data.searchResults || []).map((item) =>
      `<button type="button" data-ident="${item.ident}">${item.ident} ${item.name || ""}</button>`
    ).join("");
  }
  if (data && data.boardAirport && !$("boardAirport").matches(":focus") && !$("boardAirport").value) $("boardAirport").value = data.boardAirport;
  $("boardStatus").textContent = (data && data.boardError) || "";
  const rows = data && data.board && data.board.rows ? data.board.rows : [];
  $("boardRows").innerHTML = rows.map((row) =>
    `<tr data-id="${row.submissionId}"><td>${row.rank}</td><td>${row.callsign || ""}</td><td>${row.aircraftTitle || ""}</td><td>${row.aircraftFamily || ""}</td><td>${row.runway || ""}</td><td>${row.score}</td><td>${row.grade || ""}</td><td>${row.windKt} kt</td><td>${row.touchdownUtc ? new Date(row.touchdownUtc).toLocaleString() : ""}</td></tr>`
  ).join("");
}

function renderHistory(rows) {
  $("historyEmpty").hidden = rows.length > 0;
  $("historyList").hidden = rows.length === 0;
  const title = state.data && state.data.aircraft ? state.data.aircraft.title : "";
  $("historyArt").src = aircraftImage(title);
  const range = scoreRange(state.data && state.data.settings);
  const key = rows.map((row) => [row.id, row.score, row.grade, row.airport, row.runway, row.touchdownUtc, range.low].join(":")).join("|");
  if (state.historyKey === key && $("historyList").children.length === rows.length) return;
  state.historyKey = key;
  $("historyList").innerHTML = "";
  rows.forEach((row) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "history-row";
    button.dataset.id = String(row.id);
    const when = row.touchdownUtc ? new Date(row.touchdownUtc).toLocaleString() : "";
    const passed = row.score >= range.low;
    button.innerHTML = `<b class="${passed ? "pass" : ""}">${row.score}</b><span>${row.airport} ${row.runway}</span><span>${row.aircraft || ""}</span><span>${row.grade || ""}</span><span>${when}</span>`;
    $("historyList").appendChild(button);
  });
}

function scoreRange(settings) {
  const low = clampScore(settings && settings.scoreMinimum, 90);
  return { low, high: 100 };
}

function renderRedo(report, data) {
  const settings = data && data.settings ? data.settings : {};
  const range = scoreRange(settings);
  const outside = report.score < range.low;
  $("grade").classList.toggle("below", outside);
  const history = !!(data && data.historyReport);
  const show = !!data && !!data.canRedo && (history || (outside && !settings.continuationMode));
  $("redoBar").hidden = !show;
  if (!show) return;
  const setup = report.setup;
  const start = setup && setup.pattern
    ? `${setup.pattern}, ${Number(setup.distanceNm).toFixed(2)} nm, ${Math.round(setup.heightAboveRunwayFt)} ft, heading ${Math.round(setup.headingTrueDeg)}°`
    : "the same start";
  $("redoNote").textContent = history
    ? `Set up ${report.airport} ${report.runway} from ${start} and try this landing again.`
    : `This landing is below your minimum passing score of ${range.low}. Redo starts ${start} again.`;
}

function renderReport(report, celebrate, data) {
  $("landingEmpty").hidden = true;
  $("landingBody").hidden = false;
  renderLandingPlace(report, data || state.data);
  $("landingMeta").textContent = `${report.runway} · ${report.aircraft}`;
  renderLandingStart(report);
  const passed = passedLanding(report, data || state.data);
  $("scoreNum").textContent = report.score;
  $("scoreNum").disabled = !passed;
  $("scoreNum").classList.toggle("replay", passed);
  $("scoreNum").title = passed ? "Replay the passing celebration" : "";
  $("scoreNum").setAttribute("aria-label", passed ? `Score ${report.score}. Replay the passing celebration` : `Score ${report.score}`);
  $("scoreReplay").hidden = !passed;
  $("grade").textContent = report.grade;
  $("summary").textContent = report.summary;
  renderRedo(report, data || state.data);
  const metrics = [
    ["Vertical speed", `${Math.round(report.verticalSpeedFpm)} fpm`, metricLost(report, "Touchdown rate")],
    ["G-load", `${report.gLoad.toFixed(2)} G`, metricLost(report, "Touchdown G")],
    ["Pitch", `${report.pitchDeg.toFixed(1)}° ${report.pitchDeg >= 0 ? "nose up" : "nose down"}`, metricLost(report, "Touchdown pitch")],
    ["Bank", bankText(report.bankDeg), metricLost(report, "Touchdown bank")],
    ["Heading", `${Math.round(report.headingTrueDeg)}°`, false],
    ["Crab", `${report.crabDeg.toFixed(1)}°`, metricLost(report, "Crosswind correction")],
    ["Sideslip", `${report.sideslipDeg.toFixed(1)}°`, metricLost(report, "Crosswind correction")],
    ["Ground speed", `${Math.round(report.groundSpeedKt)} kt`, false],
    ["Airspeed", `${Math.round(report.indicatedAirspeedKt)} kt indicated`, metricLost(report, "Touchdown speed")],
    ["Centerline", `${Math.round(report.centerlineFt)} ft`, touchdownOffRunway(report)],
    ["Touchdown", `${Math.round(report.touchdownDistanceFt)} ft`, metricLost(report, "Touchdown zone")],
    ["Zone", report.inTouchdownZone ? "In zone" : "Outside zone", metricLost(report, "Touchdown zone")],
    ["Bounces", bounceMetric(report), metricLost(report, "Bounce and float")],
    ["Flaps", flapMetric(report), metricLost(report, "Landing flaps")],
    ["Wind", `${Math.round(report.windDirectionTrueDeg)}° / ${report.windKt.toFixed(0)} kt`, false],
    ["Headwind", `${report.headwindKt.toFixed(1)} kt`, false],
    ["Crosswind", `${report.crosswindKt.toFixed(1)} kt`, false]
  ];
  $("metrics").innerHTML = metrics.map(([k, v, bad]) => `<div class="metric${bad ? " bad" : ""}"><span>${k}</span><b>${v}</b></div>`).join("");
  const scored = (report.items || []).slice().sort((a, b) => (b.pointsLost || 0) - (a.pointsLost || 0));
  $("items").innerHTML = "<tr><th>Item</th><th>Measured</th><th>Target</th><th>Lost</th></tr>" +
    scored.map((item) => {
      const lost = Number(item.pointsLost) || 0;
      const mark = lost > 0 ? `-${lost}` : "0";
      const measured = item.name === "Touchdown bank" ? bankText(report.bankDeg) : item.measured;
      return `<tr><td>${item.name}</td><td>${measured}</td><td>${item.target}</td><td class="${lost > 0 ? "lost" : ""}">${mark}</td></tr>`;
    }).join("");
  const coaching = hasLandingCoaching(report, data || state.data);
  $("debrief").textContent = coaching ? shortDebrief(report) : statsDebrief(report);
  const ai = (report.aiDebrief || "").trim();
  const needsKey = !ai && !coaching;
  $("aiDebriefCard").hidden = !ai && !needsKey;
  $("aiDebrief").hidden = !ai;
  $("aiDebrief").textContent = ai;
  $("aiKeyNotice").hidden = !needsKey;
  const tips = coaching ? (report.techniques || []) : [];
  $("techniquesCard").hidden = !coaching;
  $("techniques").innerHTML = tips.length
    ? tips.map((tip) => `<div class="technique"><b>${tip.fault}</b><p>${tip.technique}</p><span>${tip.why}</span></div>`).join("")
    : "<p class='muted'>Techniques appear after a scored landing.</p>";
  drawReport();
  if (celebrate && passedLanding(report, data || state.data) && $("reveal").hidden) playReveal(report);
}

function drawMap() {
  const svg = $("map");
  const view = fitSvg(svg, 320, 560);
  const data = state.data;
  const grid = [];
  for (let x = 24; x < view.width; x += 36) grid.push(`<line x1="${x}" y1="0" x2="${x}" y2="${view.height}" stroke="rgba(126,150,170,0.08)" />`);
  for (let y = 24; y < view.height; y += 36) grid.push(`<line x1="0" y1="${y}" x2="${view.width}" y2="${y}" stroke="rgba(126,150,170,0.08)" />`);
  if (!data || !data.airport) {
    $("mapTitle").textContent = "Load an airport";
    $("mapPlace").hidden = true;
    $("mapPlace").innerHTML = "";
    renderAtis(null);
    svg.innerHTML = grid.join("") + svgText("Load an airport to draw its runways.", 24, 36, "#93a0ad", 14);
    return;
  }

  const airport = data.airport;
  const setup = data.setup;
  $("mapTitle").textContent = airport.name ? `${airport.ident}  ${airport.name}` : airport.ident;
  renderMapPlace(data.airportPlace);
  renderAtis(data.atis);
  const project = projector(airport, setup, view.width, view.height);
  const patternPoints = (setup && (setup.patternPoints || setup.pattern)) || [];
  const parts = [grid.join("")];
  const runways = visibleRunways(airport.runways || [], setup && setup.runwayIdent);
  runways.filter((runway) => !setup || runway.ident !== setup.runwayIdent).forEach((runway) => {
    parts.push(runwayShape(project, runway, false));
  });
  const landingRunway = runways.find((runway) => setup && runway.ident === setup.runwayIdent);
  if (landingRunway) parts.push(runwayShape(project, landingRunway, true));

  if (patternPoints.length > 1) {
    const points = patternPoints.map((point) => {
      const p = project(point.latitude, point.longitude);
      return `${p.x.toFixed(1)},${p.y.toFixed(1)}`;
    }).join(" ");
    parts.push(`<polyline fill="none" stroke="#4d6272" stroke-width="2" stroke-dasharray="7 6" points="${points}" />`);
    for (let i = 0; i < patternPoints.length - 1; i++) {
      const a = project(patternPoints[i].latitude, patternPoints[i].longitude);
      const b = project(patternPoints[i + 1].latitude, patternPoints[i + 1].longitude);
      const name = patternPoints[i].label;
      if (name && name !== "Threshold") parts.push(svgText(name, (a.x + b.x) / 2 + 8, (a.y + b.y) / 2 - 8, "#c5d4de", 13));
    }
  }

  if (setup && setup.path && setup.path.length) {
    const points = setup.path.map((point) => {
      const p = project(point.latitude, point.longitude);
      return `${p.x.toFixed(1)},${p.y.toFixed(1)}`;
    }).join(" ");
    parts.push(`<polyline fill="none" stroke="#7ec8e3" stroke-width="3" stroke-linejoin="round" stroke-linecap="round" points="${points}" />`);
    setup.path.forEach((point, index) => {
      if (index === 0 || index === setup.path.length - 1) return;
      const p = project(point.latitude, point.longitude);
      parts.push(`<circle cx="${p.x.toFixed(1)}" cy="${p.y.toFixed(1)}" r="6" fill="#0b1016" stroke="#7ec8e3" stroke-width="2" />`);
    });
  }

  if (landingRunway) parts.push(landingLine(project, landingRunway));
  if (setup) {
    const start = project(setup.latitude, setup.longitude);
    parts.push(aircraftMark(start.x, start.y, setup.headingTrueDeg || 0));
    parts.push(svgText(`Start · ${setup.startLeg || setup.pattern}`, start.x + 14, start.y + 4, "#e7f6fb", 13));
  }
  parts.push(scaleMark(project, airport, view.height));
  parts.push(northMark(view.width));
  svg.innerHTML = parts.join("");
}

function runwayShape(project, runway, selected) {
  const lengthNm = (runway.lengthFt || 3000) / 6076;
  const widthNm = Math.max(runway.widthFt || 150, 120) / 6076;
  const end = destination(runway.latitude, runway.longitude, runway.headingTrueDeg, lengthNm);
  const a = project(runway.latitude, runway.longitude);
  const b = project(end.lat, end.lon);
  const dx = b.x - a.x;
  const dy = b.y - a.y;
  const len = Math.hypot(dx, dy) || 1;
  const nx = -dy / len;
  const ny = dx / len;
  const mid = project((runway.latitude + end.lat) / 2, (runway.longitude + end.lon) / 2);
  const edge = destination((runway.latitude + end.lat) / 2, (runway.longitude + end.lon) / 2, runway.headingTrueDeg + 90, widthNm / 2);
  const edgePx = Math.hypot(project(edge.lat, edge.lon).x - mid.x, project(edge.lat, edge.lon).y - mid.y);
  const half = Math.max(edgePx, selected ? 9 : 7);
  const points = [
    [a.x + nx * half, a.y + ny * half],
    [b.x + nx * half, b.y + ny * half],
    [b.x - nx * half, b.y - ny * half],
    [a.x - nx * half, a.y - ny * half]
  ].map(([x, y]) => `${x.toFixed(1)},${y.toFixed(1)}`).join(" ");
  const reciprocal = reciprocalIdent(runway.ident);
  return `
    <polygon points="${points}" fill="${selected ? "#3a3324" : "#24303a"}" stroke="${selected ? "#e0b15a" : "#8b9aab"}" stroke-width="${selected ? 2.5 : 1.5}" />
    <line x1="${a.x}" y1="${a.y}" x2="${b.x}" y2="${b.y}" stroke="${selected ? "rgba(255,255,255,0.85)" : "rgba(220,228,234,0.45)"}" stroke-width="1.5" stroke-dasharray="8 7" />
    <line x1="${a.x + nx * half * 0.7}" y1="${a.y + ny * half * 0.7}" x2="${a.x - nx * half * 0.7}" y2="${a.y - ny * half * 0.7}" stroke="${selected ? "#f4f7fa" : "#c5d0d8"}" stroke-width="2" />
    ${svgText(runway.ident, a.x - dx / len * 28 - 10, a.y - dy / len * 28, selected ? "#f6e2b3" : "#d5dee6", selected ? 15 : 12)}
    ${reciprocal ? svgText(reciprocal, b.x + dx / len * 16 - 10, b.y + dy / len * 16, selected ? "#f6e2b3" : "#d5dee6", selected ? 15 : 12) : ""}
  `;
}

function landingLine(project, runway) {
  const aimFt = aimingPointFt(runway.lengthFt || 3000);
  const aim = destination(runway.latitude, runway.longitude, runway.headingTrueDeg, aimFt / 6076);
  const threshold = project(runway.latitude, runway.longitude);
  const aimPoint = project(aim.lat, aim.lon);
  const dx = aimPoint.x - threshold.x;
  const dy = aimPoint.y - threshold.y;
  const len = Math.hypot(dx, dy) || 1;
  const nx = -dy / len;
  const ny = dx / len;
  const bars = [-1, 1].map((side) => `<line x1="${aimPoint.x + nx * side * 4}" y1="${aimPoint.y + ny * side * 4}" x2="${aimPoint.x + nx * side * 11}" y2="${aimPoint.y + ny * side * 11}" stroke="#f4f7fa" stroke-width="3" />`).join("");
  return `
    <line x1="${threshold.x}" y1="${threshold.y}" x2="${aimPoint.x}" y2="${aimPoint.y}" stroke="#7ec8e3" stroke-width="3" />
    ${bars}
    ${svgText("Aiming point", aimPoint.x + 14, aimPoint.y - 8, "#f4f7fa", 12)}
  `;
}

function aimingPointFt(lengthFt) {
  const metres = lengthFt * 0.3048;
  if (metres < 800) return 150 / 0.3048;
  if (metres < 1200) return 250 / 0.3048;
  if (metres < 2400) return 300 / 0.3048;
  return 400 / 0.3048;
}

function visibleRunways(runways, selectedIdent) {
  const used = new Set();
  const shown = [];
  runways.forEach((runway) => {
    if (used.has(runway.ident)) return;
    const opposite = runways.find((other) => other.ident === reciprocalIdent(runway.ident));
    const chosen = opposite && opposite.ident === selectedIdent ? opposite : runway;
    shown.push(chosen);
    used.add(runway.ident);
    if (opposite) used.add(opposite.ident);
  });
  return shown;
}

function near(lat1, lon1, lat2, lon2) {
  return Math.hypot((lat1 - lat2) * 60, (lon1 - lon2) * 60) < 0.15;
}

function aircraftMark(x, y, heading) {
  return `<polygon points="0,-11 8,9 0,5 -8,9" fill="#7ec8e3" transform="translate(${x.toFixed(1)} ${y.toFixed(1)}) rotate(${heading})" />`;
}

function scaleMark(project, airport, height) {
  const a = project(airport.latitude, airport.longitude);
  const bPoint = destination(airport.latitude, airport.longitude, 90, 1);
  const b = project(bPoint.lat, bPoint.lon);
  const px = Math.max(24, Math.hypot(b.x - a.x, b.y - a.y));
  const x = 18;
  const y = height - 22;
  return `
    <path d="M${x} ${y} H${x + px} M${x} ${y - 5} V${y + 5} M${x + px} ${y - 5} V${y + 5}" fill="none" stroke="#d5dee6" stroke-width="2" />
    ${svgText("1 NM", x, y - 10, "#d5dee6", 12)}
  `;
}

function northMark(width) {
  const x = width - 28;
  const y = 28;
  return `
    <polygon points="${x},${y - 12} ${x + 6},${y + 8} ${x},${y + 3} ${x - 6},${y + 8}" fill="#e7edf2" />
    ${svgText("N", x - 4, y + 22, "#e7edf2", 12)}
  `;
}

function reciprocalIdent(ident) {
  const match = /^(\d{1,2})([LRC]?)$/.exec(ident || "");
  if (!match) return "";
  const number = ((Number(match[1]) + 17) % 36) + 1;
  const side = match[2] === "L" ? "R" : match[2] === "R" ? "L" : match[2];
  return String(number).padStart(2, "0") + side;
}

function drawReport() {
  const report = state.data && state.data.report;
  if (!report) return;
  drawTrack($("top"), report, "top");
  drawTrack($("side"), report, "side");
  drawRunway($("runway"), report);
}

function fitSvg(el, minWidth, minHeight) {
  const rect = el.getBoundingClientRect();
  const width = Math.max(minWidth, Math.round(rect.width || minWidth));
  const height = Math.max(minHeight, Math.round(rect.height || minHeight));
  el.setAttribute("viewBox", `0 0 ${width} ${height}`);
  return { width, height };
}

function escapeXml(text) {
  return String(text ?? "").replace(/[&<>"']/g, (ch) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&apos;" }[ch]));
}

function svgText(text, x, y, color, size, extra = "") {
  return `<text x="${x.toFixed(1)}" y="${y.toFixed(1)}" fill="${color}" font-size="${size}" font-weight="650" font-family="Segoe UI, sans-serif" paint-order="stroke" stroke="rgba(8,12,16,0.85)" stroke-width="4" ${extra}>${escapeXml(text)}</text>`;
}

function hasLandingCoaching(report, data) {
  const ai = ((report && report.aiDebrief) || "").trim();
  const hasKey = !!(data && data.settings && data.settings.hasOpenAiKey);
  return !!(ai || hasKey);
}

function statsDebrief(report) {
  const lines = [`Score ${report.score}, ${report.grade}.`];
  if (report.summary) lines.push(report.summary);
  lines.push(`Touchdown ${Math.round(report.verticalSpeedFpm)} fpm, ${Number(report.gLoad || 0).toFixed(2)} G, pitch ${Number(report.pitchDeg || 0).toFixed(1)}°, bank ${bankText(report.bankDeg)}.`);
  lines.push(`Airspeed ${Math.round(report.indicatedAirspeedKt)} kt indicated, ground speed ${Math.round(report.groundSpeedKt)} kt, heading ${Math.round(report.headingTrueDeg)}°, crab ${Number(report.crabDeg || 0).toFixed(1)}°, sideslip ${Number(report.sideslipDeg || 0).toFixed(1)}°.`);
  lines.push(`Centreline ${Math.round(report.centerlineFt)} ft, touchdown ${Math.round(report.touchdownDistanceFt)} ft, ${report.inTouchdownZone ? "in the zone" : "outside the zone"}, ${report.bounceCount || 0} bounce${report.bounceCount === 1 ? "" : "s"}.`);
  lines.push(`Wind ${Math.round(report.windDirectionTrueDeg || 0)}° at ${Math.round(report.windKt || 0)} kt, headwind ${Number(report.headwindKt || 0).toFixed(1)} kt, crosswind ${Number(report.crosswindKt || 0).toFixed(1)} kt.`);
  const lost = (report.items || []).filter((item) => item.pointsLost > 0.2).sort((a, b) => b.pointsLost - a.pointsLost).slice(0, 3);
  if (lost.length) lines.push("Largest point losses: " + lost.map((item) => `${item.name.toLowerCase()} (${Number(item.pointsLost).toFixed(1)})`).join(", ") + ".");
  return lines.join("\n\n");
}

function shortDebrief(report) {
  const lost = (report.items || []).filter((item) => item.pointsLost > 0.2).sort((a, b) => b.pointsLost - a.pointsLost);
  const lines = [report.summary || "Landing scored."];
  if (report.windKt != null) {
    lines.push(`Wind ${Math.round(report.windDirectionTrueDeg || 0)}° at ${Math.round(report.windKt)} kt, headwind ${(report.headwindKt || 0).toFixed(1)} kt, crosswind ${(report.crosswindKt || 0).toFixed(1)} kt.`);
  }
  if (!lost.length) {
    lines.push("The scored items stayed inside their targets. Keep the same picture on the next approach.");
  } else {
    lines.push("Next focus: " + lost.slice(0, 3).map((item) => item.name.toLowerCase()).join(", ") + ".");
    lines.push("The score table has the measured values, and the techniques below are the practice for those items.");
  }
  return lines.join("\n\n");
}

function usableTrack(report) {
  return (report.track || []).filter((point) => {
    const crossNm = (point.crossFt || 0) / 6076.11549;
    return Math.hypot(point.alongNm || 0, crossNm) <= 20;
  });
}

function steadyTrack(track) {
  if (track.length < 3) return track;
  const heights = track.map((point) => point.heightFt || 0);
  return track.map((point, index) => {
    const window = heights.slice(Math.max(0, index - 5), index + 6).sort((a, b) => a - b);
    return Object.assign({}, point, { heightFt: window[Math.floor(window.length / 2)] });
  });
}

function glidepathPoints(track, x, y) {
  const finals = track.filter((point) => !point.onGround && (point.alongNm || 0) < 0 && Math.abs(point.crossFt || 0) <= 900);
  if (!finals.length) return "";
  const start = Math.min(...finals.map((point) => point.alongNm));
  const points = [];
  for (let i = 0; i <= 32; i++) {
    const along = start + (0 - start) * (i / 32);
    const height = Math.max(-along, 0) * 6076.11549 * Math.tan(3 * Math.PI / 180);
    points.push(`${x(along).toFixed(1)},${y(height).toFixed(1)}`);
  }
  return points.join(" ");
}

function drawTrack(svg, report, mode) {
  const view = fitSvg(svg, 320, 280);
  const track = mode === "side" ? steadyTrack(usableTrack(report)) : usableTrack(report);
  if (!track.length) {
    svg.innerHTML = "";
    return;
  }
  const left = 54;
  const right = 16;
  const top = 28;
  const bottom = 28;
  const xs = track.map((p) => p.alongNm);
  const minX = Math.min(...xs, -0.2);
  const maxX = Math.max(...xs, 0.4);
  const x = (nm) => left + ((nm - minX) / Math.max(maxX - minX, 0.2)) * (view.width - left - right);
  const plotH = view.height - top - bottom;
  if (mode === "top") {
    const span = Math.max(120, ...track.map((p) => Math.abs(p.crossFt || 0)), (report.runwayWidthFt || 80) / 2) * 1.2;
    const y = (crossFt) => top + plotH / 2 + (crossFt / span) * (plotH / 2);
    const points = track.map((point) => `${x(point.alongNm).toFixed(1)},${y(point.crossFt || 0).toFixed(1)}`).join(" ");
    svg.innerHTML = `
      <line x1="${left}" y1="${y(0)}" x2="${view.width - right}" y2="${y(0)}" stroke="#d5dee6" stroke-width="1.5" stroke-dasharray="8 8" />
      <polyline fill="none" stroke="#7eb6d9" stroke-width="2" stroke-linejoin="round" stroke-linecap="round" points="${points}" />
      ${svgText("Left", 8, top + 12, "#e7edf2", 13)}
      ${svgText(Math.round(span) + " ft", 8, top + 28, "#93a0ad", 11)}
      ${svgText("Centreline", 8, y(0) - 6, "#93a0ad", 11)}
      ${svgText("Right", 8, view.height - bottom - 16, "#e7edf2", 13)}
      ${svgText(Math.round(span) + " ft", 8, view.height - bottom, "#93a0ad", 11)}
      ${svgText(minX.toFixed(1) + " NM", left, view.height - 8, "#93a0ad", 11)}
      ${svgText("Threshold", Math.max(left, x(0) - 28), view.height - 8, "#93a0ad", 11)}
    `;
    return;
  }
  const finals = track.filter((point) => !point.onGround && (point.alongNm || 0) < 0 && Math.abs(point.crossFt || 0) <= 900);
  const glideStartFt = finals.length ? Math.max(...finals.map((point) => -point.alongNm)) * 6076.11549 * Math.tan(3 * Math.PI / 180) : 0;
  const span = Math.max(200, ...track.map((p) => p.heightFt || 0), glideStartFt) * 1.12;
  const y = (heightFt) => view.height - bottom - (Math.max(0, heightFt) / span) * plotH;
  const points = track.map((point) => `${x(point.alongNm).toFixed(1)},${y(point.heightFt || 0).toFixed(1)}`).join(" ");
  const glideLine = glidepathPoints(track, x, y);
  svg.innerHTML = `
    <line x1="${left}" y1="${y(0)}" x2="${view.width - right}" y2="${y(0)}" stroke="#d5dee6" stroke-width="1.5" />
    <polyline fill="none" stroke="#d7a441" stroke-width="1.5" stroke-dasharray="6 6" stroke-linejoin="round" points="${glideLine}" />
    <polyline fill="none" stroke="#7eb6d9" stroke-width="2" stroke-linejoin="round" stroke-linecap="round" points="${points}" />
    ${svgText(Math.round(span) + " ft", view.width - 64, top + 4, "#93a0ad", 11)}
    ${svgText("Runway", 8, y(0) - 6, "#93a0ad", 11)}
    ${svgText(minX.toFixed(1) + " NM", left, view.height - 8, "#93a0ad", 11)}
    ${svgText("Threshold", Math.max(left, x(0) - 28), view.height - 8, "#93a0ad", 11)}
  `;
}

function drawRunway(svg, report) {
  const view = fitSvg(svg, 480, 220);
  const x0 = 40, y = 78, w = view.width - 80, h = 78;
  const zoneW = w * Math.min(1, (report.touchdownZoneFt || 3000) / Math.max(report.runwayLengthFt || 1, 1));
  const tdX = x0 + w * Math.max(0, Math.min(1, (report.touchdownDistanceFt || 0) / Math.max(report.runwayLengthFt || 1, 1)));
  const tdY = Math.max(y + 8, Math.min(y + h - 8, y + h / 2 + ((report.centerlineFt || 0) / Math.max(report.runwayWidthFt || 150, 1)) * h));
  const labelX = Math.min(tdX + 10, view.width - 96);
  svg.innerHTML = `
    <rect x="${x0}" y="${y}" width="${w}" height="${h}" fill="#2c333c" />
    <rect x="${x0}" y="${y}" width="${zoneW}" height="${h}" fill="rgba(215,164,65,0.18)" />
    <line x1="${x0}" y1="${y + h / 2}" x2="${x0 + w}" y2="${y + h / 2}" stroke="#e7edf2" stroke-width="2" stroke-dasharray="12 12" />
    <line x1="${x0}" y1="${y}" x2="${x0}" y2="${y + h}" stroke="#f4f7fa" stroke-width="3" />
    <circle cx="${tdX}" cy="${tdY}" r="7" fill="#7eb6d9" />
    ${svgText("Threshold", x0, y - 14, "#e7edf2", 13)}
    ${svgText("Left", x0 + w - 34, y + 16, "#e7edf2", 13)}
    ${svgText("Right", x0 + w - 42, y + h - 8, "#e7edf2", 13)}
    ${svgText("Touchdown zone", x0 + 8, y + h + 22, "#e7edf2", 13)}
    ${svgText("Touchdown", labelX, tdY - 10, "#e7edf2", 13)}
  `;
}

function metricLost(report, name) {
  return (report.items || []).some((item) => item.name === name && (Number(item.pointsLost) || 0) > 0.2);
}

function flapMetric(report) {
  const item = (report.items || []).find((entry) => entry.name === "Landing flaps");
  if (!item || !item.measured) return "Not scored";
  const measured = item.measured;
  const flaps = (measured.match(/flaps \d+(?:\.\d+)?[°%]/) || [])[0];
  if (/too early/i.test(measured)) return flaps ? `${flaps}, too early` : "Too early";
  if (/too late/i.test(measured)) return flaps ? `${flaps}, too late` : "Too late";
  if (/on time/i.test(measured)) return flaps ? `${flaps}, on time` : "On time";
  return measured;
}

function bounceMetric(report) {
  const item = (report.items || []).find((entry) => entry.name === "Bounce and float");
  const floated = !!(item && /floated/i.test(item.measured || ""));
  const count = Number(report.bounceCount) || 0;
  if (floated && count === 0) return "Floated";
  if (floated) return `${count}, floated`;
  return String(count);
}

function touchdownOffRunway(report) {
  const zone = (report.items || []).find((item) => item.name === "Touchdown zone");
  return !!(zone && (Number(zone.pointsLost) || 0) > 0.2 && /off the runway/i.test(zone.measured || ""));
}

function passedLanding(report, data) {
  if (!report) return false;
  return report.score >= scoreRange(data && data.settings).low;
}

let revealFrame = 0;
let revealTimer = 0;
let revealPlaying = false;
let celebrateAudio = null;
let celebrateGain = null;

function unlockCelebrateAudio() {
  const AudioCtx = window.AudioContext || window.webkitAudioContext;
  if (!AudioCtx) return null;
  if (!celebrateAudio) celebrateAudio = new AudioCtx();
  if (celebrateAudio.state === "suspended") celebrateAudio.resume().catch(() => {});
  return celebrateAudio;
}

function celebrationSoundOn() {
  if ($("celebrationSoundSetting") && !$("celebrationSoundSetting").checked) return false;
  const settings = state.data && state.data.settings;
  return !(settings && settings.celebrationSound === false);
}

function stopConfettiSound() {
  if (!celebrateGain || !celebrateAudio) return;
  try {
    const now = celebrateAudio.currentTime;
    celebrateGain.gain.cancelScheduledValues(now);
    celebrateGain.gain.setTargetAtTime(0.0001, now, 0.03);
  } catch (err) {}
  celebrateGain = null;
}

function playConfettiSound() {
  if (!celebrationSoundOn()) return;
  const ctx = unlockCelebrateAudio();
  if (!ctx) return;
  stopConfettiSound();
  const now = ctx.currentTime;
  const master = ctx.createGain();
  master.gain.setValueAtTime(0.0001, now);
  master.gain.exponentialRampToValueAtTime(0.9, now + 0.05);
  master.gain.exponentialRampToValueAtTime(0.0001, now + 1.8);
  master.connect(ctx.destination);
  celebrateGain = master;

  const length = Math.floor(ctx.sampleRate * 1.1);
  const buffer = ctx.createBuffer(1, length, ctx.sampleRate);
  const samples = buffer.getChannelData(0);
  for (let i = 0; i < length; i++) {
    samples[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / length, 1.7);
  }
  const noise = ctx.createBufferSource();
  noise.buffer = buffer;
  const filter = ctx.createBiquadFilter();
  filter.type = "bandpass";
  filter.frequency.setValueAtTime(1500, now);
  filter.frequency.exponentialRampToValueAtTime(820, now + 1);
  filter.Q.value = 0.6;
  const noiseGain = ctx.createGain();
  noiseGain.gain.value = 0.72;
  noise.connect(filter);
  filter.connect(noiseGain);
  noiseGain.connect(master);
  noise.start(now);
  noise.stop(now + 1.1);

  [0.03, 0.13, 0.24, 0.38].forEach((offset, index) => {
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = "sine";
    osc.frequency.setValueAtTime(480 + index * 55, now + offset);
    osc.frequency.exponentialRampToValueAtTime(220, now + offset + 0.07);
    gain.gain.setValueAtTime(0.0001, now + offset);
    gain.gain.exponentialRampToValueAtTime(0.028, now + offset + 0.016);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + offset + 0.08);
    osc.connect(gain);
    gain.connect(master);
    osc.start(now + offset);
    osc.stop(now + offset + 0.09);
  });
}

function closeReveal() {
  cancelAnimationFrame(revealFrame);
  clearTimeout(revealTimer);
  revealPlaying = false;
  stopConfettiSound();
  const overlay = $("reveal");
  if (!overlay) return;
  overlay.hidden = true;
  overlay.classList.remove("show-copy");
  overlay.onclick = null;
  show("landing");
}

function playReveal(report) {
  const overlay = $("reveal");
  const canvas = $("revealCanvas");
  if (!overlay || !canvas || revealPlaying) return;
  cancelAnimationFrame(revealFrame);
  clearTimeout(revealTimer);
  revealPlaying = true;
  overlay.hidden = false;
  overlay.classList.remove("show-copy");
  $("revealKicker").textContent = "You passed";
  $("revealScore").textContent = "0";
  $("revealGrade").textContent = "";
  $("revealPlace").textContent = "";
  const ctx = canvas.getContext("2d");
  const stars = Array.from({ length: 110 }, () => ({
    x: Math.random(),
    y: Math.random() * 0.42,
    r: Math.random() * 1.5 + 0.3,
    tw: Math.random() * Math.PI * 2
  }));
  const confetti = [];
  const sparks = [];
  const smoke = [];
  const start = performance.now();
  let last = start;
  let touched = false;
  let confettiWave = 0;
  const touchAt = 3200;
  const revealAt = 3700;
  const confettiColors = ["#f4d27a", "#fff6df", "#8ed392", "#7eb6d9", "#ffffff", "#d7a441", "#f0a35a", "#e7edf2"];

  function addConfetti(piece) {
    confetti.push(Object.assign({
      w: 8 + Math.random() * 8,
      h: 12 + Math.random() * 10,
      rot: Math.random() * Math.PI,
      spin: (Math.random() - 0.5) * 0.22,
      wobble: Math.random() * Math.PI * 2,
      color: confettiColors[confetti.length % confettiColors.length],
      life: 1
    }, piece));
  }

  function rainConfetti(width, count) {
    for (let i = 0; i < count; i++) {
      addConfetti({
        x: Math.random() * width,
        y: -30 - Math.random() * 220,
        vx: (Math.random() - 0.5) * 1.8,
        vy: 1.6 + Math.random() * 2.6
      });
    }
  }

  function cannonConfetti(x, y, direction, count) {
    for (let i = 0; i < count; i++) {
      addConfetti({
        x: x + (Math.random() - 0.5) * 24,
        y: y + (Math.random() - 0.5) * 16,
        vx: direction * (2.4 + Math.random() * 5.5) + (Math.random() - 0.5) * 1.6,
        vy: -(5.5 + Math.random() * 6.5)
      });
    }
  }

  function sparkBurst(x, y, count) {
    for (let i = 0; i < count; i++) {
      const angle = -Math.PI + Math.random() * Math.PI;
      const speed = 1.2 + Math.random() * 3.4;
      sparks.push({
        x, y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed - 1.2,
        life: 1,
        size: 1.6 + Math.random() * 2.2,
        color: i % 2 ? "#fff6df" : "#f4d27a"
      });
    }
  }

  function frame(now) {
    if (!revealPlaying) return;
    const dt = Math.min(32, now - last) / 16.67;
    last = now;
    const elapsed = now - start;
    const width = canvas.clientWidth || 840;
    const height = canvas.clientHeight || 500;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const pixelW = Math.round(width * dpr);
    const pixelH = Math.round(height * dpr);
    if (canvas.width !== pixelW || canvas.height !== pixelH) {
      canvas.width = pixelW;
      canvas.height = pixelH;
    }
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const horizon = height * 0.4;
    const near = height + 24;
    const farHalf = Math.max(38, width * 0.05);
    const nearHalf = width * 0.47;
    const cx = width / 2;
    const top = horizon + 2;
    const lightsOn = Math.min(1, elapsed / 1100);

    const sky = ctx.createLinearGradient(0, 0, 0, horizon + 40);
    sky.addColorStop(0, "#050914");
    sky.addColorStop(0.55, "#12263c");
    sky.addColorStop(1, "#c98445");
    ctx.fillStyle = sky;
    ctx.fillRect(0, 0, width, height);
    stars.forEach((star) => {
      const blink = 0.25 + Math.sin(elapsed / 260 + star.tw) * 0.35;
      ctx.fillStyle = `rgba(255,248,234,${Math.max(0.08, blink)})`;
      ctx.beginPath();
      ctx.arc(star.x * width, star.y * height, star.r, 0, Math.PI * 2);
      ctx.fill();
    });
    const glow = ctx.createRadialGradient(cx, horizon, 10, cx, horizon, width * 0.42);
    glow.addColorStop(0, "rgba(255, 196, 110, 0.38)");
    glow.addColorStop(1, "rgba(255, 196, 110, 0)");
    ctx.fillStyle = glow;
    ctx.fillRect(0, horizon - 80, width, 180);

    const ground = ctx.createLinearGradient(0, horizon, 0, height);
    ground.addColorStop(0, "#141b22");
    ground.addColorStop(1, "#090d12");
    ctx.fillStyle = ground;
    ctx.fillRect(0, horizon, width, height - horizon);

    ctx.beginPath();
    ctx.moveTo(cx - farHalf, top);
    ctx.lineTo(cx + farHalf, top);
    ctx.lineTo(cx + nearHalf, near);
    ctx.lineTo(cx - nearHalf, near);
    ctx.closePath();
    const asphalt = ctx.createLinearGradient(0, top, 0, near);
    asphalt.addColorStop(0, "#1b232c");
    asphalt.addColorStop(0.2, "#343c46");
    asphalt.addColorStop(1, "#1c232b");
    ctx.fillStyle = asphalt;
    ctx.fill();

    ctx.strokeStyle = `rgba(244, 247, 250, ${0.25 + lightsOn * 0.65})`;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.moveTo(cx - farHalf + 5, top);
    ctx.lineTo(cx - nearHalf + 16, near);
    ctx.moveTo(cx + farHalf - 5, top);
    ctx.lineTo(cx + nearHalf - 16, near);
    ctx.stroke();

    for (let i = 0; i < 14; i++) {
      const depth = Math.pow((i + 0.35) / 14, 1.55);
      const y = top + depth * (near - top);
      const markW = 2.4 + depth * 11;
      const markH = 8 + depth * 34;
      ctx.fillStyle = `rgba(244, 247, 250, ${0.2 + lightsOn * 0.72})`;
      ctx.fillRect(cx - markW / 2, y, markW, markH);
    }

    const chase = (elapsed / 90) % 16;
    for (let i = 0; i < 16; i++) {
      const depth = Math.pow((i + 0.4) / 16, 1.5);
      const y = top + depth * (near - top);
      const half = farHalf + (nearHalf - farHalf) * depth;
      const lit = lightsOn * (0.35 + (Math.abs(i - chase) < 1.2 ? 0.65 : 0.25));
      ctx.globalAlpha = lit;
      drawRunwayLight(ctx, cx - half - 8, y, 1.6 + depth * 3.4);
      drawRunwayLight(ctx, cx + half + 8, y, 1.6 + depth * 3.4);
      ctx.globalAlpha = 1;
    }

    const thresholdDepth = 0.78;
    const thresholdY = top + thresholdDepth * (near - top);
    const thresholdHalf = farHalf + (nearHalf - farHalf) * thresholdDepth;
    ctx.fillStyle = `rgba(111, 191, 115, ${lightsOn})`;
    for (let i = -4; i <= 4; i++) {
      if (i === 0) continue;
      ctx.fillRect(cx + i * thresholdHalf * 0.16 - 3, thresholdY, 6, 10);
    }

    for (let i = 0; i < 8; i++) {
      const depth = 0.08 + i * 0.07;
      const y = top + depth * (near - top);
      const pulse = lightsOn * (0.35 + Math.max(0, Math.sin(elapsed / 80 - i)) * 0.65);
      ctx.globalAlpha = pulse;
      drawRunwayLight(ctx, cx, y, 2.2);
      ctx.globalAlpha = 1;
    }

    const approach = Math.min(1, Math.max(0, (elapsed - 280) / 2920));
    const eased = 1 - Math.pow(1 - approach, 2.4);
    const depth = 0.1 + eased * 0.68;
    const y = top + depth * (near - top);
    const planeW = 36 + depth * Math.min(width * 0.62, 560);
    const planeH = planeW * ((bootPlane.naturalHeight || 368) / (bootPlane.naturalWidth || 1224));
    const airborne = Math.max(0, 1 - eased);
    const flare = elapsed > touchAt - 280 ? Math.max(0, 1 - (elapsed - (touchAt - 280)) / 280) : 1;
    const planeY = y - planeH * (0.72 + airborne * 0.55 * flare) - (elapsed > touchAt ? Math.sin(Math.min(1, (elapsed - touchAt) / 180) * Math.PI) * 6 : 0);

    const beam = ctx.createRadialGradient(cx, planeY + planeH * 0.62, 4, cx, planeY + planeH * 0.9, planeW * 0.55);
    beam.addColorStop(0, "rgba(255, 244, 210, 0.55)");
    beam.addColorStop(1, "rgba(255, 244, 210, 0)");
    ctx.fillStyle = beam;
    ctx.beginPath();
    ctx.moveTo(cx - 6, planeY + planeH * 0.58);
    ctx.lineTo(cx - planeW * 0.28, y + 18);
    ctx.lineTo(cx + planeW * 0.28, y + 18);
    ctx.closePath();
    ctx.fill();

    ctx.fillStyle = "rgba(0, 0, 0, 0.34)";
    ctx.beginPath();
    ctx.ellipse(cx, y + 6, planeW * 0.28, 8 + depth * 10, 0, 0, Math.PI * 2);
    ctx.fill();

    if (bootPlane.complete && bootPlane.naturalWidth) {
      ctx.drawImage(bootPlane, cx - planeW / 2, planeY, planeW, planeH);
    } else {
      ctx.fillStyle = "#f4f7fa";
      ctx.beginPath();
      ctx.ellipse(cx, planeY + planeH * 0.55, planeW * 0.08, planeH * 0.28, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillRect(cx - planeW * 0.46, planeY + planeH * 0.48, planeW * 0.92, 6);
    }

    if (!touched && elapsed >= touchAt) {
      touched = true;
      sparkBurst(cx, thresholdY, 36);
      cannonConfetti(width * 0.08, height * 0.78, 1, 70);
      cannonConfetti(width * 0.92, height * 0.78, -1, 70);
      rainConfetti(width, 90);
      playConfettiSound();
      for (let i = 0; i < 18; i++) {
        smoke.push({
          x: cx + (Math.random() - 0.5) * planeW * 0.28,
          y: thresholdY + 4,
          r: 8 + Math.random() * 10,
          vx: (Math.random() - 0.5) * 1.4,
          vy: -0.4 - Math.random() * 0.8,
          life: 1
        });
      }
    }
    if (touched && confettiWave < 3 && elapsed > touchAt + 500 + confettiWave * 700) {
      rainConfetti(width, 55);
      confettiWave += 1;
    }

    if (touched) {
      const flash = Math.max(0, 1 - (elapsed - touchAt) / 480);
      ctx.fillStyle = `rgba(255, 236, 196, ${flash * 0.42})`;
      ctx.fillRect(0, 0, width, height);
      const ring = (elapsed - touchAt) / 1100;
      ctx.strokeStyle = `rgba(240, 212, 138, ${Math.max(0, 0.9 - ring)})`;
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.ellipse(cx, thresholdY, 30 + ring * width * 0.34, 10 + ring * 54, 0, 0, Math.PI * 2);
      ctx.stroke();
      ctx.strokeStyle = `rgba(142, 211, 146, ${Math.max(0, 0.7 - ring)})`;
      ctx.beginPath();
      ctx.ellipse(cx, thresholdY, 18 + ring * width * 0.22, 8 + ring * 36, 0, 0, Math.PI * 2);
      ctx.stroke();
    }

    smoke.forEach((puff) => {
      puff.x += puff.vx * dt;
      puff.y += puff.vy * dt;
      puff.r += 0.35 * dt;
      puff.life -= 0.012 * dt;
      ctx.fillStyle = `rgba(220, 226, 232, ${Math.max(0, puff.life) * 0.28})`;
      ctx.beginPath();
      ctx.arc(puff.x, puff.y, puff.r, 0, Math.PI * 2);
      ctx.fill();
    });

    sparks.forEach((spark) => {
      spark.x += spark.vx * dt;
      spark.y += spark.vy * dt;
      spark.vy += 0.06 * dt;
      spark.life -= 0.02 * dt;
      ctx.globalAlpha = Math.max(0, spark.life);
      ctx.fillStyle = spark.color;
      ctx.beginPath();
      ctx.arc(spark.x, spark.y, spark.size, 0, Math.PI * 2);
      ctx.fill();
      ctx.globalAlpha = 1;
    });

    if (elapsed > revealAt) {
      const rays = Math.min(1, (elapsed - revealAt) / 700);
      ctx.save();
      ctx.translate(cx, height * 0.2);
      ctx.globalAlpha = rays * 0.18;
      for (let i = 0; i < 14; i++) {
        ctx.rotate((Math.PI * 2) / 14);
        ctx.fillStyle = i % 2 ? "#d7a441" : "#fff6df";
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.lineTo(18, height);
        ctx.lineTo(-18, height);
        ctx.fill();
      }
      ctx.restore();
      overlay.classList.add("show-copy");
    }

    const countT = Math.min(1, Math.max(0, (elapsed - revealAt) / 1000));
    $("revealScore").textContent = String(Math.round(report.score * (1 - Math.pow(1 - countT, 3))));
    if (countT > 0.7) {
      $("revealGrade").textContent = report.grade || "Passed";
      $("revealPlace").textContent = [report.airport, report.runway].filter(Boolean).join("  ·  ");
    }

    const vignette = ctx.createRadialGradient(cx, height * 0.55, height * 0.18, cx, height * 0.55, height * 0.82);
    vignette.addColorStop(0, "rgba(0, 0, 0, 0)");
    vignette.addColorStop(1, "rgba(4, 7, 10, 0.42)");
    ctx.fillStyle = vignette;
    ctx.fillRect(0, 0, width, height);

    confetti.forEach((piece) => {
      piece.x += piece.vx * dt;
      piece.y += piece.vy * dt;
      piece.vy += 0.045 * dt;
      piece.vx *= Math.pow(0.992, dt);
      piece.rot += piece.spin * dt;
      piece.wobble += 0.16 * dt;
      if (piece.y > height + 30) piece.life = 0;
      const flutter = 0.28 + Math.abs(Math.cos(piece.wobble)) * 0.72;
      ctx.save();
      ctx.globalAlpha = Math.max(0, piece.life);
      ctx.translate(piece.x, piece.y);
      ctx.rotate(piece.rot);
      ctx.fillStyle = piece.color;
      ctx.fillRect(-piece.w * flutter / 2, -piece.h / 2, Math.max(2, piece.w * flutter), piece.h);
      ctx.restore();
    });

    revealFrame = requestAnimationFrame(frame);
  }

  revealFrame = requestAnimationFrame(frame);
  $("revealReport").onclick = (event) => {
    event.stopPropagation();
    closeReveal();
  };
}

function projector(airport, setup, width, height) {
  const pts = [];
  (airport.runways || []).forEach((runway) => {
    pts.push(local(airport.latitude, airport.longitude, runway.latitude, runway.longitude));
    const end = destination(runway.latitude, runway.longitude, runway.headingTrueDeg, (runway.lengthFt || 3000) / 6076);
    pts.push(local(airport.latitude, airport.longitude, end.lat, end.lon));
  });
  if (setup) {
    pts.push(local(airport.latitude, airport.longitude, setup.latitude, setup.longitude));
    (setup.path || []).forEach((point) => pts.push(local(airport.latitude, airport.longitude, point.latitude, point.longitude)));
    (setup.patternPoints || []).forEach((point) => pts.push(local(airport.latitude, airport.longitude, point.latitude, point.longitude)));
  }
  const xs = pts.map((p) => p.x), ys = pts.map((p) => p.y);
  const minX = Math.min(...xs, -0.4), maxX = Math.max(...xs, 0.4);
  const minY = Math.min(...ys, -0.4), maxY = Math.max(...ys, 0.4);
  const pad = 48;
  const scale = Math.min((width - pad * 2) / Math.max(maxX - minX, 0.2), (height - pad * 2) / Math.max(maxY - minY, 0.2));
  const usedW = (maxX - minX) * scale;
  const usedH = (maxY - minY) * scale;
  const originX = (width - usedW) / 2;
  const originY = (height - usedH) / 2;
  return (plat, plon) => {
    const p = local(airport.latitude, airport.longitude, plat, plon);
    return {
      x: originX + (p.x - minX) * scale,
      y: originY + (maxY - p.y) * scale
    };
  };
}

function local(lat0, lon0, lat, lon) {
  const nmY = (lat - lat0) * 60;
  const nmX = (lon - lon0) * 60 * Math.cos(lat0 * Math.PI / 180);
  return { x: nmX, y: nmY };
}

function destination(lat, lon, heading, distanceNm) {
  const br = heading * Math.PI / 180;
  const lat2 = lat + (distanceNm / 60) * Math.cos(br);
  const lon2 = lon + (distanceNm / 60) * Math.sin(br) / Math.cos(lat * Math.PI / 180);
  return { lat: lat2, lon: lon2 };
}

window.addEventListener("resize", () => {
  if (state.view === "approach") {
    drawMap();
    renderGlideGuide();
  }
  if (state.view === "landing") drawReport();
});

function applySidebar(width, collapsed, persist) {
  const nextWidth = Math.min(360, Math.max(168, Number(width) || 220));
  state.sidebarWidth = nextWidth;
  state.sidebarCollapsed = !!collapsed;
  document.documentElement.style.setProperty("--sidebar-width", (state.sidebarCollapsed ? 72 : nextWidth) + "px");
  document.body.classList.toggle("sidebar-collapsed", state.sidebarCollapsed);
  $("sidebarCollapse").setAttribute("aria-label", state.sidebarCollapsed ? "Expand sidebar" : "Collapse sidebar");
  $("sidebarCollapse").dataset.tip = state.sidebarCollapsed ? "Expand sidebar" : "Collapse sidebar";
  if (persist) saveSidebar();
  requestAnimationFrame(() => {
    if (state.view === "approach") {
      drawMap();
      renderGlideGuide();
    }
    if (state.view === "landing") drawReport();
  });
}

function saveSidebar() {
  send("sidebar", { width: state.sidebarWidth, collapsed: state.sidebarCollapsed });
  if (!(window.chrome && window.chrome.webview)) {
    localStorage.setItem("sidebar", JSON.stringify({ width: state.sidebarWidth, collapsed: state.sidebarCollapsed }));
  }
}

function setupSidebar() {
  const saved = !(window.chrome && window.chrome.webview) ? JSON.parse(localStorage.getItem("sidebar") || "null") : null;
  applySidebar(saved ? saved.width : 232, saved ? saved.collapsed : false, false);
  $("sidebarCollapse").onclick = () => applySidebar(state.sidebarWidth, !state.sidebarCollapsed, true);
  const handle = $("sidebarResize");
  handle.addEventListener("pointerdown", (event) => {
    if (state.sidebarCollapsed) return;
    state.sidebarDragging = true;
    document.body.classList.add("sidebar-resizing");
    handle.setPointerCapture(event.pointerId);
  });
  handle.addEventListener("pointermove", (event) => {
    if (!state.sidebarDragging) return;
    applySidebar(event.clientX, false, false);
  });
  const endDrag = () => {
    if (!state.sidebarDragging) return;
    state.sidebarDragging = false;
    document.body.classList.remove("sidebar-resizing");
    saveSidebar();
  };
  handle.addEventListener("pointerup", endDrag);
  handle.addEventListener("pointercancel", endDrag);
  handle.addEventListener("dblclick", () => applySidebar(232, false, true));
}

setupSidebar();

startBoot();

if (window.chrome && window.chrome.webview) {
  window.chrome.webview.addEventListener("message", (event) => window.coachUpdate(event.data));
  send("ready");
} else {
  const demo = demoState();
  window.coachUpdate(demo);
  fetch("filter-options.json").then((response) => response.json()).then((options) => {
    demo.filterOptions = options;
    window.coachUpdate(demo);
  }).catch(() => {});
}

function renderSearch(rows) {
  $("searchResults").innerHTML = "";
  rows.forEach((row) => {
    const button = document.createElement("button");
    const place = [row.municipality, row.countryName || row.country].filter(Boolean).join(", ");
    button.textContent = `${row.name} · ${place} · ${row.ident}${row.iata ? " / " + row.iata : ""}`;
    button.onclick = () => chooseAirport(row);
    $("searchResults").appendChild(button);
  });
}

function chooseAirport(row) {
  state.choice = row;
  $("searchResults").innerHTML = "";
  $("airport").value = row.name;
  $("airportConfirm").hidden = false;
  $("confirmName").textContent = row.name;
  $("confirmMeta").textContent = `${row.municipality || "Unknown city"}, ${row.countryName || row.country} · ${row.ident}${row.iata ? " / " + row.iata : ""}`;
  drawGlobe(row);
}

function showDemoSearch(query) {
  const rows = [
    { ident: "FAOR", iata: "JNB", name: "O.R. Tambo International Airport", municipality: "Johannesburg", country: "ZA", countryName: "South Africa", latitude: -26.14, longitude: 28.25 },
    { ident: "FACT", iata: "CPT", name: "Cape Town International Airport", municipality: "Cape Town", country: "ZA", countryName: "South Africa", latitude: -33.97, longitude: 18.60 }
  ].filter((row) => `${row.name} ${row.municipality} ${row.ident} ${row.iata}`.toLowerCase().includes(query.toLowerCase()));
  renderSearch(rows);
}

async function drawGlobe(airport) {
  const svg = $("globe");
  const view = fitSvg(svg, 240, 168);
  const grid = [];
  for (let lon = -180; lon <= 180; lon += 30) {
    const x = ((lon + 180) / 360) * view.width;
    grid.push(`<line x1="${x}" y1="0" x2="${x}" y2="${view.height}" stroke="rgba(90,120,140,0.18)" />`);
  }
  for (let lat = -60; lat <= 60; lat += 30) {
    const y = ((90 - lat) / 180) * view.height;
    grid.push(`<line x1="0" y1="${y}" x2="${view.width}" y2="${y}" stroke="rgba(90,120,140,0.18)" />`);
  }
  if (!state.world) {
    try { state.world = await (await fetch("countries.geo.json")).json(); }
    catch { state.world = { features: [] }; }
  }
  const countries = (state.world.features || []).map((feature) => countryPath(feature.geometry, view.width, view.height)).filter(Boolean).join("");
  const x = ((airport.longitude + 180) / 360) * view.width;
  const y = ((90 - airport.latitude) / 180) * view.height;
  svg.innerHTML = `
    <rect width="${view.width}" height="${view.height}" fill="#0b1520" />
    ${grid.join("")}
    <path d="${countries}" fill="#2c4154" stroke="#4d6578" stroke-width="0.6" />
    <circle cx="${x}" cy="${y}" r="11" fill="none" stroke="rgba(224,177,90,0.45)" />
    <circle cx="${x}" cy="${y}" r="5" fill="#e0b15a" />
  `;
}

function countryPath(geometry, width, height) {
  if (!geometry) return "";
  const polygons = geometry.type === "Polygon" ? [geometry.coordinates] : geometry.coordinates || [];
  return polygons.map((polygon) => {
    const ring = polygon[0] || [];
    return ring.map((point, index) => {
      const x = ((point[0] + 180) / 360) * width;
      const y = ((90 - point[1]) / 180) * height;
      return `${index === 0 ? "M" : "L"}${x.toFixed(1)} ${y.toFixed(1)}`;
    }).join(" ") + " Z";
  }).join(" ");
}

function startLabel(name) {
  return {
    "Straight-in": "Final, straight in",
    "Left downwind": "Left downwind, then base, then final",
    "Right downwind": "Right downwind, then base, then final",
    "Left base": "Left base, then final",
    "Right base": "Right base, then final",
    "Left traffic": "Left downwind, farther out",
    "Right traffic": "Right downwind, farther out",
    "Short final": "Short final",
    "Long final": "Long final",
    "High and close": "Final, high and close",
    "Offset left": "Join final from the left",
    "Offset right": "Join final from the right"
  }[name] || name;
}

function renderLegs(setup) {
  const start = setup.startLeg || "Final";
  const patternName = (setup.pattern || "").toLowerCase();
  const side = patternName.includes("right") ? "right" : patternName.includes("left") ? "left" : "left or right";
  const legs = [
    ["Downwind", `Parallel to the runway, opposite the landing direction. The runway is on your ${side}.`],
    ["Base", "The turn toward the runway. You fly across, toward the final approach."],
    ["Final", "Lined up with the runway, descending to land."]
  ];
  const order = ["Downwind", "Base", "Final"];
  const startIndex = Math.max(0, order.indexOf(start));
  $("legs").innerHTML = legs.map(([name, meaning], index) => {
    const stateClass = index === startIndex ? "current" : "";
    const note = index < startIndex ? "Already behind you on this start." : index === startIndex ? "You start here." : "Still ahead.";
    return `<div class="leg ${stateClass}"><b>${name}</b><span>${meaning} ${note}</span></div>`;
  }).join("");
}

function runwayEnd(ident, latitude, longitude, headingTrueDeg, lengthFt) {
  return { ident, latitude, longitude, headingTrueDeg, lengthFt, widthFt: 200 };
}

function glideHeightFt(distanceNm) {
  return distanceNm * 6076.11549 * Math.tan(3 * Math.PI / 180);
}

function renderGlideGuide() {
  const guide = $("glideGuide");
  if (!guide) return;
  const distance = Number($("distance").value);
  const height = Number($("height").value);
  if (!(distance > 0) || !(height > 0)) {
    guide.className = "glide-guide";
    $("glideStatus").textContent = "";
    return;
  }
  const target = Math.round(glideHeightFt(distance));
  const delta = Math.round(height - target);
  let tone = "on";
  let status = "Start is on the 3° path.";
  if (delta > 50) {
    tone = "high";
    status = `Start is ${delta} ft high.`;
  } else if (delta < -50) {
    tone = "low";
    status = `Start is ${Math.abs(delta)} ft low.`;
  }
  guide.className = `glide-guide ${tone}`;
  $("glideStatus").textContent = status;
  drawGlideGraph(distance, height, target);
}

function renderKeyStatus(saved) {
  const typed = $("apiKey").value.trim();
  const status = $("keyStatus");
  $("apiKey").placeholder = saved ? "Key saved. Paste a new one to replace it." : "Paste your OpenAI key";
  if (typed && saved) {
    status.textContent = "A key is already saved. Save to replace it with the new one.";
    status.className = "key-status pending";
    return;
  }
  if (typed) {
    status.textContent = "New key entered. Save to keep it.";
    status.className = "key-status pending";
    return;
  }
  if (saved) {
    status.textContent = "A key is saved on this computer.";
    status.className = "key-status saved";
    return;
  }
  status.textContent = "No key saved yet.";
  status.className = "key-status missing";
}

function setMatchGlide(on) {
  $("matchGlide").checked = on;
  $("matchGlideSetting").checked = on;
  if (state.data && state.data.settings) state.data.settings.matchGlideHeight = on;
}

function applyMatchedHeight() {
  if (!$("matchGlide").checked) return;
  if (/downwind|base/i.test($("pattern").value || "")) return;
  const distance = Number($("distance").value);
  if (!(distance > 0)) return;
  $("height").value = Math.round(glideHeightFt(distance));
}

function drawGlideGraph(distanceNm, heightFt, targetFt) {
  const svg = $("glideGraph");
  if (!svg) return;
  const view = fitSvg(svg, 240, 156);
  const width = view.width;
  const height = view.height;
  const grid = [];
  for (let x = 18; x < width; x += 28) grid.push(`<line x1="${x}" y1="0" x2="${x}" y2="${height}" stroke="rgba(126,150,170,0.08)" />`);
  for (let y = 16; y < height; y += 28) grid.push(`<line x1="0" y1="${y}" x2="${width}" y2="${y}" stroke="rgba(126,150,170,0.08)" />`);
  const left = 28;
  const right = width - 18;
  const top = 16;
  const bottom = height - 22;
  const maxNm = Math.max(distanceNm, 3) * 1.08;
  const maxFt = Math.max(heightFt, targetFt, glideHeightFt(maxNm), 1200) * 1.12;
  const xAt = (nm) => right - (nm / maxNm) * (right - left);
  const yAt = (ft) => bottom - (ft / maxFt) * (bottom - top);
  const startX = xAt(distanceNm);
  const startY = yAt(heightFt);
  svg.innerHTML = `
    <rect width="${width}" height="${height}" fill="#0b1016" />
    ${grid.join("")}
    <line x1="${left}" y1="${bottom}" x2="${right}" y2="${bottom}" stroke="#2a3440" />
    <polygon points="${right - 16},${bottom} ${right + 2},${bottom} ${right + 2},${bottom - 5} ${right - 16},${bottom - 5}" fill="#3a3324" stroke="#e0b15a" stroke-width="2" />
    <line x1="${xAt(maxNm)}" y1="${yAt(glideHeightFt(maxNm))}" x2="${xAt(0)}" y2="${yAt(0)}" stroke="#8b9aab" stroke-width="2" stroke-dasharray="5 5" />
    <line x1="${startX}" y1="${startY}" x2="${xAt(0)}" y2="${yAt(0)}" stroke="#e0b15a" stroke-width="2.5" />
    <circle cx="${startX}" cy="${startY}" r="5.5" fill="#e0b15a" stroke="#f6e2b3" stroke-width="1.5" />
    ${svgText(`${distanceNm.toFixed(1)} NM`, left, height - 6, "#93a0ad", 11)}
    ${svgText("Runway", right - 42, height - 6, "#93a0ad", 11)}
    ${svgText("3° path", left, 12, "#8b9aab", 11)}
    ${svgText("Your slope", left + 52, 12, "#e0b15a", 11)}
  `;
}

function previewApproach() {
  if (window.chrome && window.chrome.webview) {
    send("preview", values());
    return;
  }
  if (!state.data || !state.data.airport) return;
  state.data.setup = buildDemoSetup(state.data.airport, values());
  state.data.surprises = values().surprises;
  window.coachUpdate(state.data);
}

function renderAircraft(aircraft) {
  const ready = aircraft && aircraft.ready;
  $("aircraftEmpty").hidden = !!ready;
  $("aircraftBody").hidden = !ready;
  if (!ready) return;
  $("aircraftName").textContent = aircraft.title;
  $("aircraftLive").textContent = aircraft.onGround
    ? `On the ground · ${aircraft.altitudeAglFt} ft above the surface`
    : `Airborne · ${aircraft.altitudeAglFt} ft above ground`;
  $("aircraftChips").innerHTML = [
    `${aircraft.indicatedAirspeedKt} kt`,
    aircraft.flapsText || `Flaps ${aircraft.flapsPercent}%`,
    `Gear ${aircraft.gearDown ? "down" : "up"}`,
    `Pitch ${aircraft.pitchDeg ?? 0}° ${(aircraft.pitchDeg ?? 0) >= 0 ? "nose up" : "nose down"}`,
    ...(aircraft.fuelPercent ? [`Fuel ${aircraft.fuelPercent}%`] : [])
  ].map((text) => `<span>${text}</span>`).join("");
  $("aircraftArt").innerHTML = `<img src="${aircraftImage(aircraft.title)}" alt="">`;
  const landing = [
    ["Approach speed", `${aircraft.approachSpeedKt} kt`, "Target speed on final", true],
    ["Landing flaps", aircraft.landingFlapsDeg ? `${aircraft.landingFlapsDeg}° full` : (aircraft.landingFlapsTarget || "Landing setting"), aircraft.landingFlapsNote || "Use the landing flap setting for this aircraft", false],
    ["Stall, landing", `${aircraft.stallSpeedKt} kt`, "Full flaps, gear down", false],
    ["Stall, clean", aircraft.stallCleanKt ? `${aircraft.stallCleanKt} kt` : "Not published", "Flaps up", false],
    ["Landing pitch", `${aircraft.targetPitchDeg}° nose up`, "Typical flare attitude. Positive is nose up.", false]
  ];
  const other = [
    ["Rotation speed", aircraft.rotationSpeedKt ? `${aircraft.rotationSpeedKt} kt` : "Not published", "Minimum rotate speed from the aircraft"],
    ["Takeoff speed", aircraft.takeoffSpeedKt ? `${aircraft.takeoffSpeedKt} kt` : "Not published", "Design takeoff speed"],
    ["Minimum runway", `${aircraft.minRunwayFt} ft`, "Shortest runway this coach will pick"]
  ];
  $("aircraftLanding").innerHTML = landing.map(([name, value, note, primary]) => `<div class="metric${primary ? " primary" : ""}"><span>${name}</span><b>${value}</b><span>${note}</span></div>`).join("");
  $("aircraftStats").innerHTML = other.map(([name, value, note]) => `<div class="metric"><span>${name}</span><b>${value}</b><span>${note}</span></div>`).join("");
}

function aircraftKind(title) {
  const name = (title || "").toLowerCase();
  const rules = [
    ["a380", /a380/],
    ["a350", /a350/],
    ["a330", /a330|a310|a340/],
    ["a320", /a32nx|a320|a319|a321|a20n|a21n|a19n/],
    ["b747", /747/],
    ["b787", /787/],
    ["b777", /777/],
    ["b737", /737/],
    ["atr", /\batr\b|atr42|atr72|atr 42|atr 72/],
    ["vision", /vision jet|sf50/],
    ["citation", /citation|cj4|longitude/],
    ["kingair", /king air|kingair|baron/],
    ["pc12", /pc-12|pc12|pc 12/],
    ["tbm", /\btbm\b/],
    ["caravan", /caravan|cessna 208|\b208b?\b/],
    ["da40", /da40|da62|dv20|diamond/],
    ["sr22", /sr22|sr20/],
    ["bonanza", /bonanza/],
    ["high", /172|152|182|206|skyhawk|cub|beaver|pc-6|pc6/],
    ["jet", /crj|embraer|e175|e190|e195|a220|a318/]
  ];
  for (const [kind, pattern] of rules) {
    if (pattern.test(name)) return kind;
  }
  if (/cessna/.test(name)) return "high";
  if (/cirrus/.test(name)) return "sr22";
  return "low";
}

function aircraftImage(title) {
  return `plane-${aircraftKind(title)}.png`;
}

function normalizeHeading(deg) {
  return (deg % 360 + 360) % 360;
}

function patternLegs(runway, side, extraDownwindNm) {
  const lengthNm = Math.max(runway.lengthFt, 3000) / 6076;
  const back = normalizeHeading(runway.headingTrueDeg + 180);
  const sideHeading = normalizeHeading(runway.headingTrueDeg + (side > 0 ? 90 : -90));
  const far = destination(runway.latitude, runway.longitude, runway.headingTrueDeg, lengthNm + extraDownwindNm);
  const downwind = destination(far.lat, far.lon, sideHeading, 1);
  const baseAbeam = destination(runway.latitude, runway.longitude, back, 1);
  const base = destination(baseAbeam.lat, baseAbeam.lon, sideHeading, 1);
  const final = destination(runway.latitude, runway.longitude, back, 1);
  return {
    downwind: { latitude: downwind.lat, longitude: downwind.lon, label: "Downwind" },
    base: { latitude: base.lat, longitude: base.lon, label: "Base" },
    final: { latitude: final.lat, longitude: final.lon, label: "Final" },
    threshold: { latitude: runway.latitude, longitude: runway.longitude, label: "Threshold" }
  };
}

function buildDemoSetup(airport, choice) {
  const runway = (airport.runways || []).find((item) => item.ident === "03L") || airport.runways[0];
  const pattern = choice.pattern || "Left downwind";
  const elevation = 5558;
  if (pattern === "Left downwind" || pattern === "Right downwind" || pattern === "Left base" || pattern === "Right base") {
    const side = pattern.includes("Right") ? 1 : -1;
    const start = pattern.includes("base") ? "Base" : "Downwind";
    const legs = patternLegs(runway, side, 0.3);
    const path = start === "Base" ? [legs.base, legs.final, legs.threshold] : [legs.downwind, legs.base, legs.final, legs.threshold];
    const heading = start === "Base" ? normalizeHeading(runway.headingTrueDeg - side * 90) : normalizeHeading(runway.headingTrueDeg + 180);
    const turn = side < 0 ? "left" : "right";
    return {
      airportIdent: airport.ident, runwayIdent: runway.ident, pattern, distanceNm: start === "Base" ? 1 : 3.6,
      heightAboveRunwayFt: start === "Base" ? 800 : 1000, seaLevelAltitudeFt: elevation + (start === "Base" ? 800 : 1000),
      airspeedKt: start === "Base" ? 70 : 75, headingTrueDeg: heading, latitude: path[0].latitude, longitude: path[0].longitude,
      startLeg: start, path, patternPoints: [legs.downwind, legs.base, legs.final, legs.threshold],
      patternBrief: start === "Base"
        ? `Start on ${turn} base for runway ${runway.ident}. Base is the leg across, toward the runway. Then turn ${turn} onto final and line up with the runway.`
        : `Start on ${turn} downwind for runway ${runway.ident}. Downwind is parallel to the runway, flown opposite the landing direction, with the runway on your ${turn}. Then turn ${turn} onto base, and turn ${turn} again onto final.`
    };
  }
  const distance = choice.distance || 6;
  const height = choice.height || 1500;
  const start = destination(runway.latitude, runway.longitude, runway.headingTrueDeg + 180, distance);
  const path = [
    { latitude: start.lat, longitude: start.lon, label: "Final" },
    { latitude: runway.latitude, longitude: runway.longitude, label: "Threshold" }
  ];
  return {
    airportIdent: airport.ident, runwayIdent: runway.ident, pattern: "Straight-in", distanceNm: distance,
    heightAboveRunwayFt: height, seaLevelAltitudeFt: Math.round(elevation + height), airspeedKt: 65,
    headingTrueDeg: runway.headingTrueDeg, latitude: start.lat, longitude: start.lon, startLeg: "Final",
    path, patternPoints: path,
    patternBrief: `Start on final for runway ${runway.ident}. Final is the leg lined up with the runway, descending to land.`
  };
}

function demoAirportState() {
  const airport = {
    ident: "FAOR", name: "O. R. Tambo", latitude: -26.14, longitude: 28.24,
    runways: [
      runwayEnd("03L", -26.15, 28.23, 30, 14000),
      runwayEnd("03R", -26.148, 28.246, 30, 11000)
    ]
  };
  return {
    airport,
    airportPlace: { name: "O.R. Tambo International Airport", municipality: "Johannesburg", region: "ZA-GT", regionName: "Gauteng", country: "ZA", countryName: "South Africa", continent: "AF", continentName: "Africa" },
    runwayReason: "Runway 03L has the most headwind.",
    atis: {
      station: "FAOR",
      raw: "METAR FAOR 301930Z 10006KT 050V130 CAVOK 24/17 Q1025 NOSIG",
      observed: "30 19:30 UTC",
      wind: "100° at 6 kt",
      visibility: "CAVOK, 10 km or more",
      weather: "None",
      clouds: "CAVOK",
      temperature: "24°C, dewpoint 17°C",
      pressure: "1025 hPa",
      flightCategory: "VFR",
      runway: "03L",
      runwayWind: "Headwind 2.1 kt, crosswind 5.6 kt from the right",
      runwayReason: "Runway 03L has the most headwind (2.1 kt).",
      source: "Live METAR",
      note: ""
    },
    setup: buildDemoSetup(airport, { pattern: "Left downwind", distance: 3.6, height: 1000 })
  };
}

function demoState() {
  return {
    status: "Demo preview",
    connected: false,
    aircraft: { ready: true, title: "Cessna 172 Skyhawk", approachSpeedKt: 65, stallSpeedKt: 48, stallCleanKt: 53, rotationSpeedKt: 55, takeoffSpeedKt: 55, targetPitchDeg: 5, minRunwayFt: 2500, landingFlapsDeg: 30, landingFlapsTarget: "flaps 30° full", landingFlapsNote: "This aircraft has flap settings 0°, 10°, 20°, and 30°. A normal landing may use any of those. 30° full is the usual landing setting. 20° is common in gusts or a strong crosswind.", maxFlapsDeg: 30, indicatedAirspeedKt: 0, flapsPercent: 100, flapsText: "flaps 30°", gearDown: true, onGround: true, altitudeAglFt: 0, pitchDeg: 1.2, fuelPercent: 58 },
    patterns: ["Straight-in", "Left downwind", "Right downwind", "Left base", "Right base"],
    surprises: true,
    canNext: true,
    canPlace: true,
    canRedo: false,
    historyReport: false,
    history: [
      { id: 1, airport: "FAOR", runway: "03L", aircraft: "Cessna 172", score: 94, grade: "Excellent", touchdownUtc: "2026-12-30T18:10:00Z" },
      { id: 2, airport: "FACT", runway: "01", aircraft: "Cessna 172", score: 88, grade: "Good", touchdownUtc: "2026-12-30T17:40:00Z" },
      { id: 3, airport: "FALA", runway: "07", aircraft: "Cessna 172", score: 41, grade: "Unsafe", touchdownUtc: "2026-12-30T16:55:00Z" }
    ],
    filterOptions: {
      continents: [{ code: "AF", name: "Africa" }, { code: "EU", name: "Europe" }, { code: "NA", name: "North America" }],
      countries: [{ code: "ZA", name: "South Africa", continent: "AF" }, { code: "GB", name: "United Kingdom", continent: "EU" }, { code: "US", name: "United States", continent: "NA" }]
    },
    settings: { scoreMinimum: 90, scoreMaximum: 100, continent: "", country: "", airportSize: "", daylight: "day", openAiModel: "gpt-4.1-mini", startImmediately: false, matchGlideHeight: true, showMfdRoute: false, continuationMode: false, celebrationSound: true, hasOpenAiKey: false },
    runwayReason: "",
    searchResults: [],
    airport: null,
    airportPlace: null,
    reportPlace: { name: "O.R. Tambo International Airport", municipality: "Johannesburg", region: "ZA-GT", regionName: "Gauteng", country: "ZA", countryName: "South Africa", continent: "AF", continentName: "Africa" },
    atis: null,
    setup: null,
    report: {
      airport: "FAOR", airportName: "O.R. Tambo International Airport", runway: "03L", aircraft: "Cessna 172", score: 94, grade: "Excellent",
      summary: "This was a controlled approach and landing.",
      verticalSpeedFpm: -139, gLoad: 1.17, pitchDeg: 6.7, bankDeg: 0.8, headingTrueDeg: 36,
      crabDeg: 2.1, sideslipDeg: 1.9, groundSpeedKt: 56, indicatedAirspeedKt: 52,
      centerlineFt: -2, touchdownDistanceFt: 2177, inTouchdownZone: true, bounceCount: 0,
      windDirectionTrueDeg: 312, windKt: 10, headwindKt: 4, crosswindKt: 8,
      runwayLengthFt: 14000, runwayWidthFt: 200, touchdownZoneFt: 3000,
      debrief: "Score 94, Excellent. This was a controlled approach and landing.",
      techniques: [],
      items: [
        { name: "Touchdown rate", measured: "-139 fpm", target: "at or below 120 fpm", pointsLost: 0.4 },
        { name: "Touchdown G", measured: "1.17 G", target: "at or below 1.20 G", pointsLost: 0 },
        { name: "Touchdown pitch", measured: "6.7° nose up", target: "about 5° nose up", pointsLost: 0 },
        { name: "Touchdown bank", measured: "0.8° left wing down", target: "within 5° of level", pointsLost: 0 },
        { name: "Touchdown speed", measured: "52.0 kt indicated", target: "65 kt indicated", pointsLost: 3.5 },
        { name: "Touchdown zone", measured: "2177 ft from the threshold", target: "in the landing zone", pointsLost: 0 },
        { name: "Bounce and float", measured: "0 bounce(s)", target: "no bounce, no long float", pointsLost: 0 },
        { name: "Landing flaps", measured: "flaps 30° selected at 1.6 nm, 510 ft, on time", target: "flaps 30° by 500 ft", pointsLost: 0 },
        { name: "Crosswind correction", measured: "crosswind 8 kt", target: "crab into wind or a wing-low correction", pointsLost: 0 },
        { name: "Stable at 500 ft", measured: "on speed and path", target: "stable approach", pointsLost: 0 },
        { name: "Glidepath", measured: "80 ft high", target: "3 degree path", pointsLost: 3.2 }
      ],
      track: Array.from({ length: 24 }, (_, i) => ({ alongNm: -2 + i * 0.1, crossFt: Math.sin(i / 3) * 20, heightFt: Math.max(0, 700 - i * 30), glideFt: Math.max(0, 640 - i * 28) }))
    }
  };
}
