'use client';

import React, { createContext, useContext, useSyncExternalStore, ReactNode } from 'react';
import { UserDto, logoutMezon } from './api';

export interface User {
  id: string;
  mezonUserId: string;
  displayName: string;
  avatarUrl?: string | null;
  role: string;
  status?: string;
  preferredLocale?: string;
  timezone?: string;
  lastSeenAt?: string | null;
  profile?: {
    level?: number;
    streakDays?: number;
    experiencePoints?: number;
    gems?: number;
  } | null;
}

export interface AuthContextType {
  user: User | null;
  token: string | null;
  loading: boolean;
  isAuthenticated: boolean;
  login: (authData: { accessToken: string; user: UserDto }) => void;
  updateUser: (userData: Partial<User>) => void;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextType>({
  user: null,
  token: null,
  loading: true,
  isAuthenticated: false,
  login: () => {},
  updateUser: () => {},
  logout: async () => {},
});

const authListeners = new Set<() => void>();
let cachedRawToken: string | null = null;
let cachedRawUser: string | null = null;
let cachedAuthSnapshot: { token: string | null; user: User | null } = { token: null, user: null };
const SERVER_AUTH_SNAPSHOT: { token: string | null; user: User | null } = { token: null, user: null };

function emitAuthChange() {
  authListeners.forEach((listener) => listener());
}

function subscribeAuthStore(callback: () => void) {
  authListeners.add(callback);
  const onStorage = () => callback();
  window.addEventListener('storage', onStorage);
  return () => {
    authListeners.delete(callback);
    window.removeEventListener('storage', onStorage);
  };
}

function getAuthSnapshot(): { token: string | null; user: User | null } {
  try {
    const storedToken = localStorage.getItem('accessToken');
    const storedUser = localStorage.getItem('user');
    if (storedToken === cachedRawToken && storedUser === cachedRawUser) {
      return cachedAuthSnapshot;
    }
    if (storedToken && storedUser) {
      const parsed = JSON.parse(storedUser) as User;
      cachedRawToken = storedToken;
      cachedRawUser = storedUser;
      cachedAuthSnapshot = { token: storedToken, user: parsed };
      return cachedAuthSnapshot;
    }
  } catch (e) {
    console.error('Lỗi khi khôi phục phiên đăng nhập:', e);
    localStorage.removeItem('accessToken');
    localStorage.removeItem('user');
  }
  cachedRawToken = null;
  cachedRawUser = null;
  cachedAuthSnapshot = SERVER_AUTH_SNAPSHOT;
  return cachedAuthSnapshot;
}

export const AuthProvider = ({ children }: { children: ReactNode }) => {
  const { user, token } = useSyncExternalStore(
    subscribeAuthStore,
    getAuthSnapshot,
    () => SERVER_AUTH_SNAPSHOT
  );
  const hydrated = useSyncExternalStore(
    () => () => {},
    () => true,
    () => false
  );
  const loading = !hydrated;

  const login = (authData: { accessToken: string; user: UserDto }) => {
    const userToSave: User = {
      id: String(authData.user.id),
      mezonUserId: authData.user.mezonUserId || '',
      displayName: authData.user.displayName || 'Mezon User',
      avatarUrl: authData.user.avatarUrl || null,
      role: authData.user.role || 'learner',
      status: authData.user.status || 'active',
      preferredLocale: authData.user.preferredLocale || 'vi-VN',
      timezone: authData.user.timezone || 'Asia/Ho_Chi_Minh',
      lastSeenAt: authData.user.lastSeenAt || null,
      profile: authData.user.profile || null,
    };

    localStorage.setItem('accessToken', authData.accessToken);
    localStorage.setItem('user', JSON.stringify(userToSave));
    emitAuthChange();
  };

  const updateUser = (userData: Partial<User>) => {
    const current = getAuthSnapshot().user;
    if (!current) return;
    const updated = { ...current, ...userData };
    localStorage.setItem('user', JSON.stringify(updated));
    emitAuthChange();
  };

  const logout = async () => {
    const currentToken = token || localStorage.getItem('accessToken');
    if (currentToken) {
      try {
        await logoutMezon(currentToken);
      } catch (err) {
        console.warn('Lỗi thu hồi token từ server (vẫn tiếp tục đăng xuất client):', err);
      }
    }

    localStorage.removeItem('accessToken');
    localStorage.removeItem('refreshToken');
    localStorage.removeItem('user');
    emitAuthChange();
  };

  return React.createElement(
    AuthContext.Provider,
    {
      value: {
        user,
        token,
        loading,
        isAuthenticated: !!user,
        login,
        updateUser,
        logout,
      },
    },
    children
  );
};

export const useAuth = () => useContext(AuthContext);