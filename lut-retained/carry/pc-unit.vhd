-- Ejerce: contador de programa de 20 bits con incrementador (+4) y sumador de desplazamiento con signo para saltos, carga y reinicio.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity ca_pc_unit is
  port (
    clk     : in  std_logic;
    rst     : in  std_logic;
    stall   : in  std_logic;
    take    : in  std_logic;
    offset  : in  signed(11 downto 0);
    pc      : out unsigned(19 downto 0);
    pc_next : out unsigned(19 downto 0)
  );
end entity ca_pc_unit;

architecture rtl of ca_pc_unit is
  signal pc_r   : unsigned(19 downto 0) := (others => '0');
  signal seq    : unsigned(19 downto 0);
  signal target : unsigned(19 downto 0);
begin
  seq    <= pc_r + 4;
  target <= unsigned(signed(pc_r) + resize(offset, 20));

  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        pc_r <= (others => '0');
      elsif stall = '0' then
        if take = '1' then
          pc_r <= target;
        else
          pc_r <= seq;
        end if;
      end if;
    end if;
  end process;

  pc      <= pc_r;
  pc_next <= seq;
end architecture rtl;
