namespace Hotel.Core.Enums;

public enum UserRole { Admin = 1, Employee = 2, Client = 3 }
public enum RoomStatus { Available = 1, Occupied = 2, Maintenance = 3 }
public enum ReservationStatus { Pending = 1, Confirmed = 2, CheckedIn = 3, CheckedOut = 4, Cancelled = 5 }
public enum PaymentMethod { Cash = 1, Card = 2, Transfer = 3 }