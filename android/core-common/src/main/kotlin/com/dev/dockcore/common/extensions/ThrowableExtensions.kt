package com.dev.dockcore.common.extensions

import java.util.Collections
import java.util.IdentityHashMap

/** Yields this exception and its causes, stopping before the same instance is visited twice. */
fun Throwable.causes(): Sequence<Throwable> = sequence {
    val visited: MutableSet<Throwable> = Collections.newSetFromMap(IdentityHashMap())
    var current: Throwable? = this@causes
    while (current != null && visited.add(current)) {
        yield(current)
        current = current.cause
    }
}
