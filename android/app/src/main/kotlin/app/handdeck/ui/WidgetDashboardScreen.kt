package app.handdeck.ui

import android.app.Activity
import android.content.res.Configuration
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.Add
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Close
import androidx.compose.material.icons.filled.DragIndicator
import androidx.compose.material.icons.filled.Edit
import androidx.compose.material.icons.filled.KeyboardArrowDown
import androidx.compose.material.icons.filled.MoreVert
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.NightsStay
import androidx.compose.material.icons.filled.OpenInFull
import androidx.compose.material.icons.filled.Dashboard
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material.icons.filled.Tune
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.material3.rememberTopAppBarState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.nestedscroll.nestedScroll
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.handdeck.R
import app.handdeck.core.net.ConnectionStatus
import app.handdeck.core.net.Phase
import app.handdeck.dash.AppConfig
import app.handdeck.dash.DashPage
import app.handdeck.dash.DashProfile
import app.handdeck.dash.DashProfiles
import app.handdeck.dash.GridEngine
import app.handdeck.dash.WidgetFields
import app.handdeck.dash.WidgetInstance
import app.handdeck.dash.WidgetTypes
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlin.math.max
import kotlin.math.roundToInt

private val GAP = 8.dp
private val PAD = 12.dp

private data class Preview(val col: Int, val row: Int, val w: Int, val h: Int)

private fun typesWithOptions(type: String) =
    type in setOf("clock_digital", "chart", "calendar", "weather") || WidgetFields.hasFields(type)

@Composable
private fun connectionColor(status: ConnectionStatus): Color = when (status.phase) {
    Phase.CONNECTED -> DockColors.Ok
    Phase.AUTH_FAILED, Phase.ERROR -> DockColors.Danger
    else -> DockColors.Warn
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun WidgetDashboardScreen(
    vm: DashboardViewModel,
    cfg: ConfigViewModel,
    onBack: () -> Unit,
    onSettings: () -> Unit,
    onAppearance: () -> Unit,
    onDesk: () -> Unit,
    onPlayer: () -> Unit = {},
    onRepair: () -> Unit,
) {
    val status by vm.status.collectAsStateWithLifecycle()
    val stats by vm.stats.collectAsStateWithLifecycle()
    val config by cfg.config.collectAsStateWithLifecycle()
    val snackbar = remember { SnackbarHostState() }
    val scope = rememberCoroutineScope()
    var editing by rememberSaveable { mutableStateOf(false) }
    var menu by remember { mutableStateOf(false) }
    var showAdd by remember { mutableStateOf(false) }
    var showProfiles by remember { mutableStateOf(false) }
    // snapshot orientacji przy otwarciu opcji – dialog w landscape nie może przełączyć układu na portrait
    var optionsCtx by remember { mutableStateOf<OptionsCtx?>(null) }

    // Dane są subskrybowane tylko, gdy ten ekran jest widoczny.
    DisposableEffect(Unit) {
        vm.setStatsWanted(true); vm.setMixerWanted(true); vm.setDevicesWanted(true); vm.setMacrosWanted(true); vm.setFocusWanted(true)
        onDispose { vm.setStatsWanted(false); vm.setMixerWanted(false); vm.setDevicesWanted(false); vm.setMacrosWanted(false); vm.setFocusWanted(false) }
    }
    LaunchedEffect(config.statsIntervalMs) { vm.setStatsInterval(config.statsIntervalMs) }
    LaunchedEffect(config.locked) { if (config.locked) editing = false }

    val profile = config.activeProfile
    val noSpace = stringResource(R.string.no_space)
    val theme = config.theme
    val fine = theme.grid == "fine"
    val hideMode = theme.hideTopBar

    // ukrycie paska powiadomień + nawigacji (Wstecz / Home / Ostatnie) – wracają po geście z krawędzi
    val view = LocalView.current
    val activity = LocalContext.current as? Activity
    DisposableEffect(theme.hideSystemBars) {
        val window = activity?.window
        val controller = window?.let { WindowCompat.getInsetsController(it, view) }
        if (theme.hideSystemBars && controller != null) {
            controller.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
            controller.hide(WindowInsetsCompat.Type.systemBars())
        } else {
            controller?.show(WindowInsetsCompat.Type.systemBars())
        }
        onDispose {
            val w = window ?: return@onDispose
            WindowCompat.getInsetsController(w, view).show(WindowInsetsCompat.Type.systemBars())
        }
    }
    // orientacja z Configuration – stabilna przy otwartym dialogu (BoxWithConstraints potrafi się „przewrócić”)
    val landscape = LocalConfiguration.current.orientation == Configuration.ORIENTATION_LANDSCAPE
    val cols = GridEngine.columns(landscape, fine)
    val layout = if (landscape) profile.landscape else profile.portrait
    val pages = layout.pages
    val pager = rememberPagerState { pages.size }
    val currentPage = pages.getOrNull(pager.currentPage)
    val metrics = LocalUiMetrics.current
    val useIndicator = theme.connectionStyle == "indicator"

    val appBarState = rememberTopAppBarState()
    val scrollBehavior = TopAppBarDefaults.enterAlwaysScrollBehavior(appBarState)
    var peekBar by rememberSaveable { mutableStateOf(false) }
    LaunchedEffect(editing, hideMode) {
        if (editing || hideMode == "never") {
            peekBar = false
            appBarState.heightOffset = 0f
            appBarState.contentOffset = 0f
        } else if (hideMode == "always") {
            peekBar = false
        }
    }
    LaunchedEffect(peekBar) {
        if (peekBar) {
            delay(3500)
            peekBar = false
        }
    }
    val showChrome = editing || hideMode == "never" || (hideMode == "always" && peekBar) || hideMode == "scroll"
    val useScrollHide = hideMode == "scroll" && !editing
    val scaffoldNested = if (useScrollHide) Modifier.nestedScroll(scrollBehavior.nestedScrollConnection) else Modifier

    Scaffold(
        modifier = scaffoldNested.fillMaxSize(),
        containerColor = DockColors.Screen,
        contentWindowInsets = WindowInsets(0, 0, 0, 0),
        snackbarHost = { SnackbarHost(snackbar) },
        bottomBar = {
            if (theme.systemStrip) {
                SystemStatusStrip(status = status, stats = stats)
            }
        },
        topBar = {
            if (showChrome) {
                TopAppBar(
                    title = {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            if (useIndicator && !editing) ConnectionDot(connectionColor(status))
                            Text(if (editing) profile.name else (status.computerName ?: ""), maxLines = 1)
                        }
                    },
                    navigationIcon = {
                        if (editing) IconButton(onClick = { editing = false }, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.Filled.Check, stringResource(R.string.done)) }
                        else IconButton(onClick = onBack, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.back)) }
                    },
                    actions = {
                        if (editing) {
                            IconButton(onClick = { showAdd = true }, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.Filled.Add, stringResource(R.string.add_widget)) }
                        } else {
                            IconButton(onClick = onPlayer, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.Filled.MusicNote, stringResource(R.string.player_only)) }
                            IconButton(onClick = onDesk, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.Filled.NightsStay, stringResource(R.string.desk_mode)) }
                            if (!config.locked) IconButton(onClick = { editing = true }, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.Filled.Edit, stringResource(R.string.edit_layout)) }
                        }
                        Box {
                            IconButton(onClick = { menu = true }, modifier = Modifier.size(metrics.minTouch)) { Icon(Icons.Filled.MoreVert, null) }
                            DropdownMenu(expanded = menu, onDismissRequest = { menu = false }) {
                                DropdownMenuItem(text = { Text(stringResource(R.string.profiles) + ": " + profile.name) }, onClick = { menu = false; showProfiles = true })
                                if (editing) MenuEditItems(cfg, profile, landscape, currentPage?.id) { menu = false }
                                DropdownMenuItem(
                                    text = { Text(stringResource(if (config.locked) R.string.unlock_layout else R.string.lock_layout)) },
                                    onClick = { menu = false; cfg.setLocked(!config.locked) },
                                )
                                DropdownMenuItem(text = { Text(stringResource(R.string.appearance)) }, onClick = { menu = false; onAppearance() })
                                DropdownMenuItem(text = { Text(stringResource(R.string.settings)) }, onClick = { menu = false; onSettings() })
                            }
                        }
                    },
                    colors = TopAppBarDefaults.topAppBarColors(containerColor = DockColors.Screen),
                    scrollBehavior = if (useScrollHide) scrollBehavior else null,
                )
            }
        },
    ) { padding ->
        // safeDrawing: przy ukrytych paskach statusBars bywa 0, cutout zostaje
        val density = LocalDensity.current
        val safeTop = with(density) { WindowInsets.safeDrawing.getTop(this).toDp() }
        val barCollapsed = !showChrome || (useScrollHide && appBarState.collapsedFraction > 0.85f)

        Box(
            Modifier
                .fillMaxSize()
                .padding(padding),
        ) {
            Column(Modifier.fillMaxSize()) {
                if (!barCollapsed && !showChrome) {
                    Spacer(Modifier.height(safeTop))
                }

                if (editing) {
                    Text(
                        stringResource(if (landscape) R.string.editing_landscape else R.string.editing_portrait),
                        Modifier.padding(horizontal = 16.dp), color = DockColors.SubText, style = MaterialTheme.typography.labelMedium,
                    )
                }
                HorizontalPager(
                    pager,
                    Modifier.weight(1f),
                    key = { pages.getOrNull(it)?.id ?: it },
                    beyondViewportPageCount = 0,
                ) { index ->
                    val page = pages[index]
                    GridPage(
                        page = page, cols = cols, editing = editing, profile = profile, landscape = landscape,
                        vm = vm, cfg = cfg, onRepair = onRepair,
                        boardScale = theme.boardScale,
                        // quick chrome w scrollu strony – znika przy przewijaniu w dół
                        scrollHeader = if (barCollapsed) {
                            {
                                CollapsedQuickChrome(
                                    safeTop = safeTop,
                                    landscape = landscape,
                                    useIndicator = useIndicator,
                                    status = status,
                                    onShowBar = {
                                        if (hideMode == "always") peekBar = true
                                        else {
                                            appBarState.heightOffset = 0f
                                            appBarState.contentOffset = 0f
                                        }
                                    },
                                    onPlayer = onPlayer,
                                    onProfiles = { showProfiles = true },
                                    onAppearance = onAppearance,
                                )
                            }
                        } else null,
                        onOptions = { id ->
                            optionsCtx = OptionsCtx(id, profile.id, landscape, page.id)
                        },
                        onEditRequest = { if (!config.locked) editing = true },
                    )
                }
                if (pages.size > 1 || editing) {
                    PageDots(pages, pager.currentPage, editing, onSelect = { scope.launch { pager.animateScrollToPage(it) } })
                }
            }

            if (showAdd && currentPage != null) {
                AddWidgetSheet(
                    onDismiss = { showAdd = false },
                    onPick = { type ->
                        showAdd = false
                        if (!cfg.addWidget(profile.id, landscape, currentPage.id, type)) scope.launch { snackbar.showSnackbar(noSpace) }
                    },
                )
            }
            optionsCtx?.let { ctx ->
                val p = config.profiles.firstOrNull { it.id == ctx.profileId }
                val lay = if (ctx.landscape) p?.landscape else p?.portrait
                val page = lay?.pages?.firstOrNull { it.id == ctx.pageId }
                val w = page?.widgets?.firstOrNull { it.id == ctx.widgetId }
                if (w != null) {
                    OptionsSheet(
                        w = w,
                        vm = vm,
                        cfg = cfg,
                        onPatch = { patch -> cfg.setWidgetOptions(ctx.profileId, ctx.landscape, ctx.pageId, w.id, patch) },
                        onDismiss = { optionsCtx = null },
                    )
                } else {
                    LaunchedEffect(ctx) { optionsCtx = null }
                }
            }
        }
    }
    if (showProfiles) ProfilesDialog(cfg, config, onDismiss = { showProfiles = false })
}

private data class OptionsCtx(val widgetId: String, val profileId: String, val landscape: Boolean, val pageId: String)

@Composable
private fun MenuEditItems(cfg: ConfigViewModel, profile: DashProfile, landscape: Boolean, pageId: String?, close: () -> Unit) {
    // strony i kopiowanie układu dotyczą aktualnej orientacji
    DropdownMenuItem(text = { Text(stringResource(R.string.add_page)) }, onClick = { close(); cfg.addPage(profile.id, landscape) })
    DropdownMenuItem(text = { Text(stringResource(R.string.delete_page)) }, onClick = { close(); pageId?.let { cfg.deletePage(profile.id, landscape, it) } })
    DropdownMenuItem(
        text = { Text(stringResource(if (landscape) R.string.copy_from_portrait else R.string.copy_from_landscape)) },
        onClick = { close(); cfg.copyLayoutFromOther(profile.id, landscape) },
    )
}

@Composable
private fun PageDots(pages: List<DashPage>, current: Int, editing: Boolean, onSelect: (Int) -> Unit) {
    Row(Modifier.fillMaxWidth().padding(vertical = 6.dp), horizontalArrangement = Arrangement.Center, verticalAlignment = Alignment.CenterVertically) {
        pages.forEachIndexed { i, p ->
            Box(
                Modifier.padding(horizontal = 5.dp).size(if (i == current) 10.dp else 8.dp)
                    .background(if (i == current) DockColors.Accent else DockColors.SubText.copy(alpha = 0.5f), CircleShape)
                    .clickable { onSelect(i) },
            )
        }
        if (editing) Text(pages.getOrNull(current)?.name?.ifBlank { null } ?: stringResource(R.string.page_n, current + 1), Modifier.padding(start = 10.dp), color = DockColors.SubText, style = MaterialTheme.typography.labelMedium)
    }
}

// ------------------------------------------------------------------ siatka

/** Chip „pokaż pasek” + player / profile / wygląd – scrolluje się z siatką. */
@Composable
private fun CollapsedQuickChrome(
    safeTop: Dp,
    landscape: Boolean,
    useIndicator: Boolean,
    status: ConnectionStatus,
    onShowBar: () -> Unit,
    onPlayer: () -> Unit,
    onProfiles: () -> Unit,
    onAppearance: () -> Unit,
) {
    Box(
        Modifier
            .fillMaxWidth()
            .padding(top = safeTop),
    ) {
        Row(
            Modifier
                .align(Alignment.TopCenter)
                .padding(top = 4.dp)
                .clickable(onClick = onShowBar)
                .background(DockColors.Surface.copy(alpha = 0.75f), MaterialTheme.shapes.small)
                .padding(horizontal = 12.dp, vertical = 6.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            if (useIndicator) ConnectionDot(connectionColor(status))
            Icon(Icons.Filled.KeyboardArrowDown, stringResource(R.string.show_top_bar), tint = DockColors.SubText, modifier = Modifier.size(18.dp))
        }
        Row(
            Modifier
                .align(Alignment.TopEnd)
                .padding(top = if (landscape) 6.dp else 4.dp, end = if (landscape) 10.dp else 4.dp),
            horizontalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            IconButton(
                onClick = onPlayer,
                modifier = Modifier.size(40.dp).background(DockColors.Surface.copy(alpha = 0.8f), CircleShape),
            ) {
                Icon(Icons.Filled.MusicNote, stringResource(R.string.player_only), tint = DockColors.Text, modifier = Modifier.size(22.dp))
            }
            IconButton(
                onClick = onProfiles,
                modifier = Modifier.size(40.dp).background(DockColors.Surface.copy(alpha = 0.8f), CircleShape),
            ) {
                Icon(Icons.Filled.Dashboard, stringResource(R.string.profiles), tint = DockColors.Text, modifier = Modifier.size(22.dp))
            }
            IconButton(
                onClick = onAppearance,
                modifier = Modifier.size(40.dp).background(DockColors.Surface.copy(alpha = 0.8f), CircleShape),
            ) {
                Icon(Icons.Filled.Settings, stringResource(R.string.appearance), tint = DockColors.Text, modifier = Modifier.size(22.dp))
            }
        }
    }
}

@Composable
internal fun GridPage(
    page: DashPage,
    cols: Int,
    editing: Boolean,
    profile: DashProfile,
    landscape: Boolean,
    vm: DashboardViewModel,
    cfg: ConfigViewModel,
    onRepair: () -> Unit,
    onOptions: (String) -> Unit,
    onEditRequest: () -> Unit = {},
    boardScale: Float = 1f,
    scrollHeader: (@Composable () -> Unit)? = null,
) {
    var preview by remember { mutableStateOf<Preview?>(null) }
    val gap = LocalUiMetrics.current.gap
    val scale = boardScale.coerceIn(0.6f, 1.25f)
    BoxWithConstraints(Modifier.fillMaxSize()) {
        // skala planszy: mniejsze komórki = „odsunięcie” widoku, treść wyśrodkowana w poziomie
        val cell: Dp = ((maxWidth - PAD * 2 - gap * (cols - 1)) / cols) * scale
        val step = cell + gap
        val gridWidth = PAD * 2 + cell * cols + gap * (cols - 1)
        val originX = ((maxWidth - gridWidth) / 2).coerceAtLeast(0.dp)
        val rows = max(GridEngine.heightInCells(page.widgets) + if (editing) 2 else 0, 2)
        Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) {
            scrollHeader?.invoke()
            Box(Modifier.fillMaxWidth().height(PAD * 2 + step * rows)) {
                if (page.widgets.isEmpty()) {
                    Text(stringResource(R.string.empty_page), Modifier.align(Alignment.Center).padding(24.dp), color = DockColors.SubText)
                }
                page.widgets.forEach { w ->
                    androidx.compose.runtime.key(w.id) {
                        WidgetCell(
                            w, cols, cell, step, gap, originX, editing, profile.id, landscape, page.id, vm, cfg, onRepair, onOptions, onEditRequest,
                        ) { preview = it }
                    }
                }
                preview?.let { p ->
                    Box(
                        Modifier.offset(originX + PAD + step * p.col, PAD + step * p.row)
                            .size(cell * p.w + gap * (p.w - 1), cell * p.h + gap * (p.h - 1))
                            .border(BorderStroke(2.dp, DockColors.Accent), MaterialTheme.shapes.large)
                            .background(DockColors.Accent.copy(alpha = 0.12f), MaterialTheme.shapes.large),
                    )
                }
            }
        }
    }
}

@Composable
private fun WidgetCell(
    w: WidgetInstance,
    cols: Int,
    cell: Dp,
    step: Dp,
    gap: Dp,
    originX: Dp,
    editing: Boolean,
    profileId: String,
    landscape: Boolean,
    pageId: String,
    vm: DashboardViewModel,
    cfg: ConfigViewModel,
    onRepair: () -> Unit,
    onOptions: (String) -> Unit,
    onEditRequest: () -> Unit,
    setPreview: (Preview?) -> Unit,
) {
    val density = LocalDensity.current
    val stepPx = with(density) { step.toPx() }
    val cur by rememberUpdatedState(w)
    var dx by remember { mutableFloatStateOf(0f) }
    var dy by remember { mutableFloatStateOf(0f) }
    var rx by remember { mutableFloatStateOf(0f) }
    var ry by remember { mutableFloatStateOf(0f) }
    var active by remember { mutableStateOf(false) }
    var quickMenu by remember { mutableStateOf(false) }
    // po zapisaniu nowego układu przesunięcia tymczasowe są zerowane
    LaunchedEffect(w) { dx = 0f; dy = 0f; rx = 0f; ry = 0f }

    val width = cell * w.w + gap * (w.w - 1)
    val height = cell * w.h + gap * (w.h - 1)
    val extraW = with(density) { rx.toDp() }
    val extraH = with(density) { ry.toDp() }

    fun target(): Pair<Int, Int> {
        val c = cur
        val col = ((c.col * stepPx + dx) / stepPx).roundToInt().coerceIn(0, max(0, cols - c.w))
        val row = ((c.row * stepPx + dy) / stepPx).roundToInt().coerceAtLeast(0)
        return col to row
    }

    fun targetSize(): Pair<Int, Int> {
        val c = cur
        val nw = ((c.w * stepPx + rx) / stepPx).roundToInt().coerceIn(1, max(1, cols - c.col))
        val nh = ((c.h * stepPx + ry) / stepPx).roundToInt().coerceAtLeast(1)
        return nw to nh
    }

    Box(
        Modifier
            .offset(originX + PAD + step * w.col, PAD + step * w.row)
            .size(width + extraW, height + extraH)
            .graphicsLayer { translationX = dx; translationY = dy; if (active) { alpha = 0.85f } },
    ) {
        CompositionLocalProvider(LocalCardFill provides true) {
            Box(
                Modifier
                    .fillMaxSize()
                    .then(
                        if (!editing) Modifier.pointerInput(w.id) {
                            detectTapGestures(onLongPress = { quickMenu = true })
                        } else Modifier,
                    ),
            ) {
                WidgetContent(w, vm, cfg, onRepair)
                DropdownMenu(expanded = quickMenu, onDismissRequest = { quickMenu = false }) {
                    if (typesWithOptions(w.type)) {
                        DropdownMenuItem(text = { Text(stringResource(R.string.widget_options)) }, onClick = { quickMenu = false; onOptions(w.id) })
                    }
                    DropdownMenuItem(text = { Text(stringResource(R.string.edit_layout)) }, onClick = { quickMenu = false; onEditRequest() })
                    DropdownMenuItem(text = { Text(stringResource(R.string.remove)) }, onClick = {
                        quickMenu = false
                        cfg.removeWidget(profileId, landscape, pageId, w.id)
                    })
                }
            }
        }
        if (editing) {
            Box(
                Modifier.fillMaxSize()
                    .background(Color.Black.copy(alpha = 0.35f), MaterialTheme.shapes.large)
                    .border(BorderStroke(1.5.dp, DockColors.Accent), MaterialTheme.shapes.large)
                    .pointerInput(w.id) {
                        detectDragGestures(
                            onDragStart = { active = true },
                            onDrag = { change, amount ->
                                change.consume()
                                dx += amount.x; dy += amount.y
                                val (c, r) = target()
                                setPreview(Preview(c, r, cur.w, cur.h))
                            },
                            onDragEnd = {
                                val (c, r) = target()
                                active = false
                                setPreview(null)
                                if (c == cur.col && r == cur.row) { dx = 0f; dy = 0f }
                                else {
                                    dx = (c - cur.col) * stepPx; dy = (r - cur.row) * stepPx
                                    cfg.moveWidget(profileId, landscape, pageId, cur.id, c, r)
                                }
                            },
                            onDragCancel = { active = false; dx = 0f; dy = 0f; setPreview(null) },
                        )
                    },
                contentAlignment = Alignment.Center,
            ) {
                Column(horizontalAlignment = Alignment.CenterHorizontally) {
                    Icon(Icons.Filled.DragIndicator, null, tint = Color.White)
                    Text(widgetTitle(w.type), color = Color.White, style = MaterialTheme.typography.labelLarge, maxLines = 1)
                }
            }
            IconButton(onClick = { cfg.removeWidget(profileId, landscape, pageId, w.id) }, modifier = Modifier.align(Alignment.TopEnd).size(40.dp)) {
                Icon(Icons.Filled.Close, stringResource(R.string.remove), tint = Color.White, modifier = Modifier.background(DockColors.Danger, CircleShape).padding(3.dp))
            }
            if (typesWithOptions(w.type)) {
                IconButton(onClick = { onOptions(w.id) }, modifier = Modifier.align(Alignment.TopStart).size(40.dp)) {
                    Icon(Icons.Filled.Tune, stringResource(R.string.widget_options), tint = Color.White, modifier = Modifier.background(DockColors.Accent, CircleShape).padding(5.dp))
                }
            }
            Box(
                Modifier.align(Alignment.BottomEnd).size(44.dp)
                    .pointerInput(w.id) {
                        detectDragGestures(
                            onDragStart = { active = true },
                            onDrag = { change, amount ->
                                change.consume()
                                rx += amount.x; ry += amount.y
                                val (nw, nh) = targetSize()
                                setPreview(Preview(cur.col, cur.row, nw, nh))
                            },
                            onDragEnd = {
                                val (nw, nh) = targetSize()
                                active = false
                                setPreview(null)
                                if (nw == cur.w && nh == cur.h) { rx = 0f; ry = 0f }
                                else {
                                    rx = (nw - cur.w) * stepPx; ry = (nh - cur.h) * stepPx
                                    cfg.resizeWidget(profileId, landscape, pageId, cur.id, nw, nh)
                                }
                            },
                            onDragCancel = { active = false; rx = 0f; ry = 0f; setPreview(null) },
                        )
                    },
                contentAlignment = Alignment.BottomEnd,
            ) {
                Icon(Icons.Filled.OpenInFull, stringResource(R.string.resize), tint = Color.White, modifier = Modifier.padding(8.dp).size(24.dp).background(DockColors.Accent, CircleShape).padding(4.dp))
            }
        }
    }
}

// ------------------------------------------------------------------ dodawanie widgetów

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun AddWidgetSheet(onDismiss: () -> Unit, onPick: (String) -> Unit) {
    ModalBottomSheet(onDismissRequest = onDismiss) {
        Column(Modifier.verticalScroll(rememberScrollState()).padding(bottom = 24.dp)) {
            Text(stringResource(R.string.add_widget), Modifier.padding(horizontal = 20.dp, vertical = 8.dp), style = MaterialTheme.typography.titleMedium)
            WidgetTypes.all.forEach { spec ->
                Text(
                    widgetTitle(spec.type),
                    Modifier.fillMaxWidth().clickable { onPick(spec.type) }.padding(horizontal = 20.dp, vertical = 14.dp),
                    style = MaterialTheme.typography.bodyLarge,
                )
            }
        }
    }
}

// ------------------------------------------------------------------ opcje widgetu

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun OptionsSheet(
    w: WidgetInstance,
    vm: DashboardViewModel,
    cfg: ConfigViewModel,
    onPatch: (Map<String, String>) -> Unit,
    onDismiss: () -> Unit,
) {
    // lokalny stan – wiele przełączników naraz, bez czekania na DataStore i bez gubienia wyboru w landscape
    var local by remember(w.id) { mutableStateOf(w.options) }
    var cityDialog by remember { mutableStateOf(false) }
    val context = androidx.compose.ui.platform.LocalContext.current
    val permLauncher = androidx.activity.compose.rememberLauncherForActivityResult(
        androidx.activity.result.contract.ActivityResultContracts.RequestPermission(),
    ) { }
    fun setOpt(key: String, value: String) {
        local = local + (key to value)
        onPatch(mapOf(key to value))
    }
    ModalBottomSheet(onDismissRequest = onDismiss) {
        Column(
            Modifier
                .fillMaxWidth()
                .heightIn(max = LocalConfiguration.current.screenHeightDp.dp * 0.85f)
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 20.dp)
                .padding(bottom = 28.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            Text(widgetTitle(w.type), style = MaterialTheme.typography.titleMedium)
            SubText(stringResource(R.string.widget_fields_note))
            LayoutModeChips(w.type, local["layout"]) { setOpt("layout", it) }
            when (w.type) {
                "clock_digital" -> {
                    SwitchRow(stringResource(R.string.opt_seconds), local["seconds"] == "true") { setOpt("seconds", it.toString()) }
                    SwitchRow(stringResource(R.string.opt_h24), local["h24"] != "false") { setOpt("h24", it.toString()) }
                }
                "chart" -> {
                    Text(stringResource(R.string.chart_metric), style = MaterialTheme.typography.labelLarge, color = DockColors.SubText)
                    WidgetTypes.chartMetrics.forEach { m ->
                        Row(
                            Modifier.fillMaxWidth().clickable { setOpt("metric", m) }.padding(vertical = 2.dp),
                            verticalAlignment = Alignment.CenterVertically,
                        ) {
                            RadioButton(selected = (local["metric"] ?: "cpu") == m, onClick = { setOpt("metric", m) })
                            Text(metricTitle(m))
                        }
                    }
                }
                "calendar" -> {
                    SwitchRow(stringResource(R.string.opt_events), local["events"] == "true") {
                        setOpt("events", it.toString())
                        if (it && !CalendarEvents.hasPermission(context)) permLauncher.launch(android.Manifest.permission.READ_CALENDAR)
                    }
                    SubText(stringResource(R.string.opt_events_note))
                }
                "weather" -> TextButton(onClick = { cityDialog = true }) { Text(stringResource(R.string.weather_set_city)) }
            }
            WidgetFields.byType[w.type]?.let { keys ->
                Text(stringResource(R.string.visible_fields), style = MaterialTheme.typography.labelLarge, color = DockColors.SubText, modifier = Modifier.padding(top = 8.dp))
                keys.forEach { key ->
                    SwitchRow(fieldLabel(key), WidgetFields.shown(local, key)) { setOpt(key, it.toString()) }
                }
            }
            TextButton(onClick = onDismiss, modifier = Modifier.align(Alignment.End).padding(top = 8.dp)) {
                Text(stringResource(R.string.done))
            }
        }
    }
    if (cityDialog) CityDialog(vm, onPick = { cfg.setWeather(it); cityDialog = false }, onClear = { cfg.setWeather(null); cityDialog = false }, onDismiss = { cityDialog = false })
}

@Composable
private fun LayoutModeChips(type: String, selected: String?, onSelect: (String) -> Unit) {
    val modes = when (type) {
        "media" -> listOf("" to R.string.layout_default, "player" to R.string.layout_player)
        "volume" -> listOf("" to R.string.layout_default, "minimal" to R.string.layout_minimal)
        "cpu", "ram", "gpu" -> listOf("" to R.string.layout_default, "hero" to R.string.layout_hero)
        "clock_digital" -> listOf("" to R.string.layout_default, "hero" to R.string.layout_hero)
        else -> return
    }
    Text(stringResource(R.string.layout_mode), style = MaterialTheme.typography.labelLarge, color = DockColors.SubText)
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        modes.forEach { (key, res) ->
            val on = (selected ?: "") == key
            Text(
                stringResource(res),
                Modifier
                    .background(if (on) DockColors.Accent.copy(alpha = 0.25f) else DockColors.Surface, MaterialTheme.shapes.small)
                    .clickable { onSelect(key) }
                    .padding(horizontal = 12.dp, vertical = 8.dp),
                color = if (on) DockColors.Accent else DockColors.Text,
                style = MaterialTheme.typography.labelLarge,
            )
        }
    }
}

@Composable
fun SwitchRow(label: String, checked: Boolean, onChange: (Boolean) -> Unit) {
    val metrics = LocalUiMetrics.current
    Row(
        Modifier.fillMaxWidth().heightIn(min = metrics.minTouch).padding(vertical = 2.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(label, Modifier.weight(1f).clickable { onChange(!checked) }, maxLines = 2)
        Switch(checked, onChange)
    }
}

@Composable
private fun fieldLabel(key: String): String = stringResource(
    when (key) {
        "show_name" -> R.string.field_name
        "show_usage" -> R.string.field_usage
        "show_bar" -> R.string.field_bar
        "show_temp" -> R.string.field_temp
        "show_clock" -> R.string.field_clock
        "show_power" -> R.string.field_power
        "show_cores" -> R.string.field_cores
        "show_vram" -> R.string.field_vram
        "show_fan" -> R.string.field_fan
        "show_detail" -> R.string.field_detail
        "show_uptime" -> R.string.field_uptime
        "show_down" -> R.string.field_down
        "show_up" -> R.string.field_up
        "show_free" -> R.string.field_free
        "show_level" -> R.string.field_level
        "show_status" -> R.string.field_status
        "show_time" -> R.string.field_time
        "show_art" -> R.string.field_art
        "show_artist" -> R.string.field_artist
        "show_album" -> R.string.field_album
        "show_seek" -> R.string.field_seek
        "show_source" -> R.string.field_source
        "show_device" -> R.string.field_device
        "show_host" -> R.string.field_host
        "show_latency" -> R.string.field_latency
        "show_transport" -> R.string.field_transport
        "show_process" -> R.string.field_show_process
        "show_mute" -> R.string.field_show_mute
        else -> R.string.unavailable
    },
)

// ------------------------------------------------------------------ profile

@Composable
private fun ProfilesDialog(cfg: ConfigViewModel, config: AppConfig, onDismiss: () -> Unit) {
    var renaming by remember { mutableStateOf<DashProfile?>(null) }
    var creating by remember { mutableStateOf(false) }
    var duplicating by remember { mutableStateOf<DashProfile?>(null) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.profiles)) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState())) {
                config.profiles.forEach { p ->
                    var menu by remember { mutableStateOf(false) }
                    Row(Modifier.fillMaxWidth().clickable { cfg.setActiveProfile(p.id) }, verticalAlignment = Alignment.CenterVertically) {
                        RadioButton(selected = p.id == config.activeProfileId, onClick = { cfg.setActiveProfile(p.id) })
                        Text(p.name, Modifier.weight(1f), maxLines = 1)
                        Box {
                            IconButton(onClick = { menu = true }) { Icon(Icons.Filled.MoreVert, null) }
                            DropdownMenu(expanded = menu, onDismissRequest = { menu = false }) {
                                DropdownMenuItem(text = { Text(stringResource(R.string.rename)) }, onClick = { menu = false; renaming = p })
                                DropdownMenuItem(text = { Text(stringResource(R.string.duplicate)) }, onClick = { menu = false; duplicating = p })
                                if (config.profiles.size > 1) DropdownMenuItem(text = { Text(stringResource(R.string.delete)) }, onClick = { menu = false; cfg.deleteProfile(p.id) })
                            }
                        }
                    }
                }
            }
        },
        confirmButton = { TextButton(onClick = { creating = true }, enabled = config.profiles.size < 12) { Text(stringResource(R.string.profile_new)) } },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.done)) } },
    )
    renaming?.let { p -> NameDialog(stringResource(R.string.rename), p.name, onDismiss = { renaming = null }) { cfg.renameProfile(p.id, it); renaming = null } }
    duplicating?.let { p -> NameDialog(stringResource(R.string.duplicate), p.name + " 2", onDismiss = { duplicating = null }) { cfg.duplicateProfile(p.id, it); duplicating = null } }
    if (creating) {
        val templates = remember { DashProfiles.templates() }
        var choice by remember { mutableStateOf(-1) } // -1 = pusty
        var name by remember { mutableStateOf("") }
        AlertDialog(
            onDismissRequest = { creating = false },
            title = { Text(stringResource(R.string.profile_new)) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp), modifier = Modifier.verticalScroll(rememberScrollState())) {
                    OutlinedTextField(name, { name = it.take(40) }, label = { Text(stringResource(R.string.profile_name)) }, singleLine = true, modifier = Modifier.fillMaxWidth())
                    Row(Modifier.fillMaxWidth().clickable { choice = -1 }, verticalAlignment = Alignment.CenterVertically) {
                        RadioButton(selected = choice == -1, onClick = { choice = -1 }); Text(stringResource(R.string.profile_empty))
                    }
                    templates.forEachIndexed { i, t ->
                        Row(Modifier.fillMaxWidth().clickable { choice = i }, verticalAlignment = Alignment.CenterVertically) {
                            RadioButton(selected = choice == i, onClick = { choice = i }); Text(t.name)
                        }
                    }
                }
            },
            confirmButton = {
                TextButton(
                    enabled = name.isNotBlank(),
                    onClick = { cfg.addProfile(templates.getOrNull(choice), name.trim()); creating = false },
                ) { Text(stringResource(R.string.save)) }
            },
            dismissButton = { TextButton(onClick = { creating = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@Composable
fun NameDialog(title: String, initial: String, onDismiss: () -> Unit, onOk: (String) -> Unit) {
    var text by remember { mutableStateOf(initial) }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(title) },
        text = { OutlinedTextField(text, { text = it.take(40) }, singleLine = true, modifier = Modifier.fillMaxWidth()) },
        confirmButton = { TextButton(enabled = text.isNotBlank(), onClick = { onOk(text.trim()) }) { Text(stringResource(R.string.save)) } },
        dismissButton = { TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) } },
    )
}
