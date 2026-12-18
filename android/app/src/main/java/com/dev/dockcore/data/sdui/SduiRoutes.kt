package com.dev.dockcore.data.sdui

import java.net.URI
import java.net.URISyntaxException

internal object SduiRoutes {
    private const val ROOT: String = "/api/sdui"
    const val NODES: String = "$ROOT/nodes"
    const val ACTIONS: String = "$ROOT/actions"

    fun isScreenRoute(route: String): Boolean {
        val uri: URI = try { URI(route) } catch (_: URISyntaxException) { return false }

        val path: String = route.substringBefore('?')
        if (path != NODES && !path.startsWith("$NODES/"))
            return false

        if (uri.fragment != null || uri.path.any { it == '\\' || it.isISOControl() })
            return false

        return uri.path.splitToSequence('/')
            .map { it.trim() }
            .filter { it.isNotEmpty() }
            .none { it == "." || it == ".." }
    }
}
