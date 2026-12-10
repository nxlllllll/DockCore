package com.dev.dockcore.sdui

import org.junit.Assert.assertEquals
import org.junit.Test

class SduiContractTest {
    @Test
    fun contractVersionIsV1() {
        assertEquals("v1", SduiContract.VERSION)
    }
}
