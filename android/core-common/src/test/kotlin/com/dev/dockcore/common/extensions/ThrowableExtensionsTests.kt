package com.dev.dockcore.common.extensions

import org.junit.Assert.assertEquals
import org.junit.Test

class ThrowableExtensionsTests {
    @Test
    fun startsWithReceiverAndVisitsEachCauseInOrder() {
        val root: Throwable = IllegalArgumentException("Invalid input")
        val middle: Throwable = IllegalStateException(root)
        val outer: Throwable = RuntimeException(middle)

        assertEquals(listOf(root), root.causes().toList())
        assertEquals(listOf(outer, middle, root), outer.causes().toList())
    }

    @Test
    fun stopsBeforeRevisitingTheSameException() {
        val first: Throwable = Throwable("Failure")
        val second: Throwable = Throwable("Failure", first)
        first.initCause(second)

        assertEquals(listOf(first, second), first.causes().take(3).toList())
    }
}
