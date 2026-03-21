export interface AuthUser {
  id: string
  displayName: string
  email: string
  gamesPlayed: number
  gamesWon: number
  gamesLost: number
  elo: number
}

interface AuthResponse {
  accessToken: string
  refreshToken: string
  expiresIn: number
  user: AuthUser
}

export const useAuth = () => {
  const config = useRuntimeConfig()
  const baseUrl = config.public.apiBase
  const user = useState<AuthUser | null>('auth-user', () => null)
  const token = useState<string | null>('auth-token', () => null)
  const refreshTokenValue = useState<string | null>('auth-refresh', () => null)

  const isLoggedIn = computed(() => !!token.value && !!user.value)

  const init = () => {
    if (import.meta.client) {
      token.value = localStorage.getItem('accessToken')
      refreshTokenValue.value = localStorage.getItem('refreshToken')
      const savedUser = localStorage.getItem('authUser')
      if (savedUser) {
        try {
          user.value = JSON.parse(savedUser)
        } catch {
          user.value = null
        }
      }
    }
  }

  const saveTokens = (response: AuthResponse) => {
    token.value = response.accessToken
    refreshTokenValue.value = response.refreshToken
    user.value = response.user
    if (import.meta.client) {
      localStorage.setItem('accessToken', response.accessToken)
      localStorage.setItem('refreshToken', response.refreshToken)
      localStorage.setItem('authUser', JSON.stringify(response.user))
    }
  }

  const clearTokens = () => {
    token.value = null
    refreshTokenValue.value = null
    user.value = null
    if (import.meta.client) {
      localStorage.removeItem('accessToken')
      localStorage.removeItem('refreshToken')
      localStorage.removeItem('authUser')
    }
  }

  const register = async (email: string, password: string, displayName: string) => {
    const response = await $fetch<AuthResponse>(`${baseUrl}/auth/register`, {
      method: 'POST',
      body: { email, password, displayName },
    })
    saveTokens(response)
    return response
  }

  const login = async (email: string, password: string) => {
    const response = await $fetch<AuthResponse>(`${baseUrl}/auth/login`, {
      method: 'POST',
      body: { email, password },
    })
    saveTokens(response)
    return response
  }

  const logout = async () => {
    try {
      if (refreshTokenValue.value) {
        await $fetch(`${baseUrl}/auth/logout`, {
          method: 'POST',
          headers: { Authorization: `Bearer ${token.value}` },
          body: { refreshToken: refreshTokenValue.value },
        })
      }
    } catch {
      // Ignore logout errors
    }
    clearTokens()
  }

  const refreshToken = async () => {
    if (!refreshTokenValue.value) {
      clearTokens()
      return false
    }
    try {
      const response = await $fetch<AuthResponse>(`${baseUrl}/auth/refresh`, {
        method: 'POST',
        body: { refreshToken: refreshTokenValue.value },
      })
      saveTokens(response)
      return true
    } catch {
      clearTokens()
      return false
    }
  }

  const getMe = async () => {
    if (!token.value) return null
    try {
      const response = await $fetch<AuthUser>(`${baseUrl}/auth/me`, {
        headers: { Authorization: `Bearer ${token.value}` },
      })
      user.value = response
      if (import.meta.client) {
        localStorage.setItem('authUser', JSON.stringify(response))
      }
      return response
    } catch {
      return null
    }
  }

  const authHeaders = computed(() => {
    if (!token.value) return {}
    return { Authorization: `Bearer ${token.value}` }
  })

  // Auto-fetch with auth headers helper
  const authFetch = async <T>(url: string, options: any = {}) => {
    try {
      return await $fetch<T>(url, {
        ...options,
        headers: {
          ...options.headers,
          ...authHeaders.value,
        },
      })
    } catch (error: any) {
      // If 401, try refreshing token once
      if (error?.response?.status === 401) {
        const refreshed = await refreshToken()
        if (refreshed) {
          return await $fetch<T>(url, {
            ...options,
            headers: {
              ...options.headers,
              ...authHeaders.value,
            },
          })
        }
      }
      throw error
    }
  }

  return {
    user,
    token,
    isLoggedIn,
    init,
    register,
    login,
    logout,
    refreshToken,
    getMe,
    authHeaders,
    authFetch,
  }
}
