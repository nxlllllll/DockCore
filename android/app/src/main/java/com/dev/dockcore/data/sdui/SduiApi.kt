package com.dev.dockcore.data.sdui

import com.dev.dockcore.data.network.IApiClient
import com.dev.dockcore.data.network.get
import com.dev.dockcore.data.network.post
import com.dev.dockcore.data.results.AppResult
import com.dev.dockcore.data.results.Failure
import com.dev.dockcore.data.results.errors.InvalidRouteError
import com.dev.dockcore.sdui.models.SduiActionRequest
import com.dev.dockcore.sdui.models.SduiScreen

internal class SduiApi(private val client: IApiClient) {
    suspend fun getScreen(route: String = SduiRoutes.NODES): AppResult<SduiScreen> {
        if (!SduiRoutes.isScreenRoute(route = route))
            return Failure(error = InvalidRouteError())

        return client.get(route = route)
    }

    suspend fun invokeAction(request: SduiActionRequest): AppResult<SduiScreen> =
        client.post(route = SduiRoutes.ACTIONS, body = request)
}
